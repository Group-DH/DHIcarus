/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    static class Msg
    {
        public const byte Move = 1, Button = 2, Wheel = 3, Key = 4, Enter = 5, Leave = 6, Clip = 7, Ping = 8, Accept = 10, Deny = 11, Bye = 12;

        public static byte[] Make(byte type, params int[] values)
        {
            var data = new byte[1 + values.Length * 4];
            data[0] = type;
            for (int i = 0; i < values.Length; i++)
            {
                int v = values[i];
                data[1 + i * 4] = (byte)(v >> 24);
                data[2 + i * 4] = (byte)(v >> 16);
                data[3 + i * 4] = (byte)(v >> 8);
                data[4 + i * 4] = (byte)v;
            }
            return data;
        }

        public static int Int(byte[] data, int index)
        {
            int at = 1 + index * 4;
            if (data.Length < at + 4) throw new System.IO.InvalidDataException();
            return (data[at] << 24) | (data[at + 1] << 16) | (data[at + 2] << 8) | data[at + 3];
        }

        public static byte[] Text(byte type, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            var data = new byte[1 + bytes.Length];
            data[0] = type;
            Buffer.BlockCopy(bytes, 0, data, 1, bytes.Length);
            return data;
        }
    }

    sealed class Share : IDisposable
    {
        enum Role { None, Controller, Controlled }

        const int Scale = 100000;
        static readonly uint[] CursorIds = { 32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650, 32651 };

        readonly object sync = new object();
        readonly Native.HookProc mouseProc, keyProc;
        Thread thread;
        Control invoker;
        IntPtr mouseHook, keyHook;
        Role role;
        Action<byte[], bool> send;
        Action entered, escape;

        int side, buttons;
        bool remote;
        Rectangle edge;
        Point park;
        readonly HashSet<uint> forwarded = new HashSet<uint>();
        readonly HashSet<uint> local = new HashSet<uint>();

        bool active;
        int entry;
        double px, py;
        readonly HashSet<int> heldButtons = new HashSet<int>();
        readonly Dictionary<uint, int> heldKeys = new Dictionary<uint, int>();
        DateTime[] escapes = new DateTime[3];
        bool escapeDown;

        List<Rectangle> monitors = new List<Rectangle>();
        DateTime monitorsAt;

        public Share()
        {
            mouseProc = MouseHook;
            keyProc = KeyHook;
        }

        public bool Remote { get { lock (sync) return remote; } }

        void EnsureThread()
        {
            if (thread != null) return;
            var ready = new ManualResetEvent(false);
            thread = new Thread(() =>
            {
                try { Native.SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch { }
                invoker = new Control();
                invoker.CreateControl();
                ready.Set();
                Application.Run();
            }) { IsBackground = true, Name = "Icarus share" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.WaitOne();
            ready.Dispose();
        }

        void OnThread(Action action)
        {
            EnsureThread();
            invoker.Invoke(action);
        }

        public void StartController(int side, Action<byte[], bool> send, Action entered)
        {
            OnThread(() =>
            {
                lock (sync)
                {
                    Unhook();
                    role = Role.Controller;
                    this.side = side;
                    this.send = send;
                    this.entered = entered;
                    remote = false;
                    buttons = 0;
                    forwarded.Clear();
                    local.Clear();
                    Hook();
                }
            });
        }

        public void StartControlled(Action<byte[], bool> send, Action escape)
        {
            OnThread(() =>
            {
                lock (sync)
                {
                    Unhook();
                    role = Role.Controlled;
                    this.send = send;
                    this.escape = escape;
                    active = false;
                    heldButtons.Clear();
                    heldKeys.Clear();
                    escapes = new DateTime[3];
                    Hook();
                }
            });
        }

        public void Stop()
        {
            if (thread == null) return;
            OnThread(() =>
            {
                lock (sync)
                {
                    if (role == Role.Controller)
                    {
                        foreach (uint vk in forwarded) Send(Msg.Make(Msg.Key, (int)vk, 0, 1), false);
                        forwarded.Clear();
                        if (remote) Return(0.5);
                    }
                    else if (role == Role.Controlled) ReleaseHeld();
                    role = Role.None;
                    remote = active = false;
                    Unhook();
                    send = null;
                }
            });
        }

        void Hook()
        {
            IntPtr module = Native.GetModuleHandle(null);
            mouseHook = Native.SetWindowsHookEx(14, mouseProc, module, 0);
            keyHook = Native.SetWindowsHookEx(13, keyProc, module, 0);
        }

        void Unhook()
        {
            if (mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(mouseHook);
            if (keyHook != IntPtr.Zero) Native.UnhookWindowsHookEx(keyHook);
            mouseHook = keyHook = IntPtr.Zero;
        }

        void Send(byte[] message, bool move)
        {
            var target = send;
            if (target != null) target(message, move);
        }

        IntPtr MouseHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var info = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                int message = (int)wParam;
                lock (sync)
                {
                    if (role == Role.Controller && ControllerMouse(message, info)) return new IntPtr(1);
                    if (role == Role.Controlled && (info.Flags & 1) == 0 && !FromTouch(info.Extra)) return new IntPtr(1);
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        static bool FromTouch(IntPtr extra)
        {
            return ((long)extra & 0xFFFFFF00) == 0xFF515700;
        }

        bool ControllerMouse(int message, Native.MSLLHOOKSTRUCT info)
        {
            if (!remote)
            {
                if (message == 0x201 || message == 0x204 || message == 0x207 || message == 0x20B) buttons++;
                else if (message == 0x202 || message == 0x205 || message == 0x208 || message == 0x20C) buttons = Math.Max(0, buttons - 1);
                else if (message == 0x200 && buttons == 0) return TryEnter(new Point(info.Pt.X, info.Pt.Y));
                return false;
            }
            if (FromTouch(info.Extra))
            {
                remote = false;
                ShowCursor();
                Send(Msg.Make(Msg.Leave, 0), false);
                return false;
            }
            switch (message)
            {
                case 0x200:
                    int dx = info.Pt.X - park.X, dy = info.Pt.Y - park.Y;
                    if (dx != 0 || dy != 0) Send(Msg.Make(Msg.Move, dx, dy), true);
                    return true;
                case 0x201: Send(Msg.Make(Msg.Button, 0, 1), false); return true;
                case 0x202: Send(Msg.Make(Msg.Button, 0, 0), false); return true;
                case 0x204: Send(Msg.Make(Msg.Button, 1, 1), false); return true;
                case 0x205: Send(Msg.Make(Msg.Button, 1, 0), false); return true;
                case 0x207: Send(Msg.Make(Msg.Button, 2, 1), false); return true;
                case 0x208: Send(Msg.Make(Msg.Button, 2, 0), false); return true;
                case 0x20B: Send(Msg.Make(Msg.Button, ((info.MouseData >> 16) & 0xFFFF) == 2 ? 4 : 3, 1), false); return true;
                case 0x20C: Send(Msg.Make(Msg.Button, ((info.MouseData >> 16) & 0xFFFF) == 2 ? 4 : 3, 0), false); return true;
                case 0x20A: Send(Msg.Make(Msg.Wheel, (short)((info.MouseData >> 16) & 0xFFFF), 0), false); return true;
                case 0x20E: Send(Msg.Make(Msg.Wheel, (short)((info.MouseData >> 16) & 0xFFFF), 1), false); return true;
            }
            return true;
        }

        bool TryEnter(Point pt)
        {
            Refresh();
            Rectangle m;
            MonitorAt(pt, out m);
            if (m.IsEmpty) return false;
            bool atEdge;
            double ratio;
            switch (side)
            {
                case 1:
                    atEdge = pt.X <= m.Left && !Neighbour(m, 1, pt);
                    ratio = (pt.Y - m.Top) / (double)m.Height;
                    break;
                case 2:
                    atEdge = pt.Y <= m.Top && !Neighbour(m, 2, pt);
                    ratio = (pt.X - m.Left) / (double)m.Width;
                    break;
                case 3:
                    atEdge = pt.Y >= m.Bottom - 1 && !Neighbour(m, 3, pt);
                    ratio = (pt.X - m.Left) / (double)m.Width;
                    break;
                default:
                    atEdge = pt.X >= m.Right - 1 && !Neighbour(m, 0, pt);
                    ratio = (pt.Y - m.Top) / (double)m.Height;
                    break;
            }
            if (!atEdge) return false;
            remote = true;
            edge = m;
            park = new Point(m.Left + m.Width / 2, m.Top + m.Height / 2);
            local.Clear();
            for (int vk = 8; vk < 255; vk++)
                if ((Native.GetAsyncKeyState(vk) & 0x8000) != 0) local.Add((uint)vk);
            Native.SetCursorPos(park.X, park.Y);
            Send(Msg.Make(Msg.Enter, side, (int)(Math.Max(0, Math.Min(1, ratio)) * Scale)), false);
            invoker.BeginInvoke(new Action(() =>
            {
                lock (sync)
                {
                    if (remote) HideCursor();
                }
            }));
            var callback = entered;
            if (callback != null) ThreadPool.QueueUserWorkItem(s => callback());
            return true;
        }

        public void Leave(double ratio)
        {
            if (thread == null) return;
            invoker.BeginInvoke(new Action(() =>
            {
                lock (sync)
                {
                    if (role == Role.Controller && remote) Return(ratio);
                }
            }));
        }

        void Return(double ratio)
        {
            remote = false;
            ShowCursor();
            ratio = Math.Max(0, Math.Min(1, ratio));
            var m = edge;
            int x, y;
            switch (side)
            {
                case 1: x = m.Left + 4; y = m.Top + (int)(ratio * (m.Height - 1)); break;
                case 2: x = m.Left + (int)(ratio * (m.Width - 1)); y = m.Top + 4; break;
                case 3: x = m.Left + (int)(ratio * (m.Width - 1)); y = m.Bottom - 5; break;
                default: x = m.Right - 5; y = m.Top + (int)(ratio * (m.Height - 1)); break;
            }
            Native.SetCursorPos(x, y);
        }

        IntPtr KeyHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                bool up = (info.Flags & 0x80) != 0;
                lock (sync)
                {
                    if (role == Role.Controller && ControllerKey(info, up)) return new IntPtr(1);
                    if (role == Role.Controlled && (info.Flags & 0x10) == 0)
                    {
                        CountEscape(info.Vk, up);
                        return new IntPtr(1);
                    }
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        bool ControllerKey(Native.KBDLLHOOKSTRUCT info, bool up)
        {
            int flags = (up ? 1 : 0) | ((info.Flags & 1) != 0 ? 2 : 0);
            if (!up)
            {
                if (remote && !local.Contains(info.Vk))
                {
                    forwarded.Add(info.Vk);
                    Send(Msg.Make(Msg.Key, (int)info.Vk, (int)info.Scan, flags), false);
                    return true;
                }
                local.Add(info.Vk);
                return false;
            }
            if (forwarded.Remove(info.Vk))
            {
                Send(Msg.Make(Msg.Key, (int)info.Vk, (int)info.Scan, flags), false);
                return true;
            }
            local.Remove(info.Vk);
            return false;
        }

        void CountEscape(uint vk, bool up)
        {
            if (vk != 0x1B) return;
            if (up)
            {
                escapeDown = false;
                return;
            }
            if (escapeDown) return;
            escapeDown = true;
            var now = DateTime.UtcNow;
            escapes[0] = escapes[1];
            escapes[1] = escapes[2];
            escapes[2] = now;
            if ((now - escapes[0]).TotalSeconds > 1.5) return;
            escapes = new DateTime[3];
            var callback = escape;
            if (callback != null) ThreadPool.QueueUserWorkItem(s => callback());
        }

        public void Receive(byte[] message)
        {
            if (thread == null || message.Length == 0) return;
            switch (message[0])
            {
                case Msg.Enter:
                    int enterSide = Msg.Int(message, 0), ratio = Msg.Int(message, 1);
                    OnThread(() => { lock (sync) if (role == Role.Controlled) Enter(enterSide, ratio / (double)Scale); });
                    break;
                case Msg.Move:
                    int dx = Msg.Int(message, 0), dy = Msg.Int(message, 1);
                    OnThread(() => { lock (sync) if (role == Role.Controlled && active) Move(dx, dy); });
                    break;
                case Msg.Button:
                    int button = Msg.Int(message, 0), down = Msg.Int(message, 1);
                    OnThread(() => { lock (sync) if (role == Role.Controlled && active) Button(button, down != 0); });
                    break;
                case Msg.Wheel:
                    int delta = Msg.Int(message, 0), horizontal = Msg.Int(message, 1);
                    OnThread(() => { lock (sync) if (role == Role.Controlled && active) MouseInput(0, 0, horizontal != 0 ? 0x1000u : 0x800u, delta); });
                    break;
                case Msg.Key:
                    uint vk = (uint)Msg.Int(message, 0);
                    int scan = Msg.Int(message, 1), keyFlags = Msg.Int(message, 2);
                    OnThread(() => { lock (sync) if (role == Role.Controlled) Key(vk, scan, keyFlags); });
                    break;
                case Msg.Leave:
                    double back = Msg.Int(message, 0) / (double)Scale;
                    OnThread(() =>
                    {
                        lock (sync)
                        {
                            if (role != Role.Controlled) return;
                            active = false;
                            foreach (int held in new List<int>(heldButtons)) Button(held, false);
                        }
                    });
                    Leave(back);
                    break;
            }
        }

        void Enter(int fromSide, double ratio)
        {
            Refresh();
            if (monitors.Count == 0) return;
            entry = fromSide == 0 ? 1 : fromSide == 1 ? 0 : fromSide == 2 ? 3 : 2;
            var candidates = Outermost(entry);
            bool vertical = entry == 0 || entry == 1;
            int from, to;
            Span(candidates, vertical, out from, out to);
            double along = from + ratio * (to - from - 1);
            Rectangle target = candidates[0];
            double best = double.MaxValue;
            foreach (var m in candidates)
            {
                double lo = vertical ? m.Top : m.Left, hi = (vertical ? m.Bottom : m.Right) - 1;
                double distance = along < lo ? lo - along : along > hi ? along - hi : 0;
                if (distance < best) { best = distance; target = m; }
            }
            double a = Math.Max(vertical ? target.Top : target.Left, Math.Min((vertical ? target.Bottom : target.Right) - 1, along));
            switch (entry)
            {
                case 0: px = target.Right - 3; py = a; break;
                case 1: px = target.Left + 2; py = a; break;
                case 2: px = a; py = target.Top + 2; break;
                default: px = a; py = target.Bottom - 3; break;
            }
            active = true;
            MoveCursor();
        }

        List<Rectangle> Outermost(int which)
        {
            var list = new List<Rectangle>();
            int extreme = which == 1 || which == 2 ? int.MaxValue : int.MinValue;
            foreach (var m in monitors)
            {
                int at = which == 0 ? m.Right : which == 1 ? m.Left : which == 2 ? m.Top : m.Bottom;
                extreme = which == 1 || which == 2 ? Math.Min(extreme, at) : Math.Max(extreme, at);
            }
            foreach (var m in monitors)
            {
                int at = which == 0 ? m.Right : which == 1 ? m.Left : which == 2 ? m.Top : m.Bottom;
                if (at == extreme) list.Add(m);
            }
            if (list.Count == 0) list.AddRange(monitors);
            return list;
        }

        static void Span(List<Rectangle> list, bool vertical, out int from, out int to)
        {
            from = int.MaxValue;
            to = int.MinValue;
            foreach (var m in list)
            {
                from = Math.Min(from, vertical ? m.Top : m.Left);
                to = Math.Max(to, vertical ? m.Bottom : m.Right);
            }
        }

        bool Beyond(Rectangle m, int which, double along)
        {
            foreach (var o in monitors)
            {
                if (o == m) continue;
                bool overlap = which == 0 || which == 1 ? o.Top <= along && o.Bottom > along : o.Left <= along && o.Right > along;
                if (!overlap) continue;
                if ((which == 0 && o.Left >= m.Right) || (which == 1 && o.Right <= m.Left) || (which == 2 && o.Bottom <= m.Top) || (which == 3 && o.Top >= m.Bottom)) return true;
            }
            return false;
        }

        void Move(int dx, int dy)
        {
            double nx = px + dx, ny = py + dy;
            Rectangle now, next;
            bool hasNow = MonitorAt(new Point((int)px, (int)py), out now);
            if (MonitorAt(new Point((int)Math.Floor(nx), (int)Math.Floor(ny)), out next))
            {
                px = nx;
                py = ny;
                MoveCursor();
                return;
            }
            if (!hasNow) MonitorAt(new Point((int)px, (int)py), out now);
            bool outward = (entry == 1 && nx < now.Left) || (entry == 0 && nx >= now.Right) || (entry == 2 && ny < now.Top) || (entry == 3 && ny >= now.Bottom);
            if (outward && heldButtons.Count == 0 && !Beyond(now, entry, entry == 0 || entry == 1 ? py : px))
            {
                bool vertical = entry == 0 || entry == 1;
                int from, to;
                Span(Outermost(entry), vertical, out from, out to);
                double ratio = ((vertical ? py : px) - from) / Math.Max(1, to - from - 1);
                active = false;
                Send(Msg.Make(Msg.Leave, (int)(Math.Max(0, Math.Min(1, ratio)) * Scale)), false);
                return;
            }
            px = Math.Max(now.Left, Math.Min(now.Right - 1, nx));
            py = Math.Max(now.Top, Math.Min(now.Bottom - 1, ny));
            MoveCursor();
        }

        void MoveCursor()
        {
            int left = Native.GetSystemMetrics(76), top = Native.GetSystemMetrics(77);
            int width = Math.Max(2, Native.GetSystemMetrics(78)), height = Math.Max(2, Native.GetSystemMetrics(79));
            int x = (int)Math.Round((px - left) * 65535.0 / (width - 1));
            int y = (int)Math.Round((py - top) * 65535.0 / (height - 1));
            MouseInput(Math.Max(0, Math.Min(65535, x)), Math.Max(0, Math.Min(65535, y)), 0x1u | 0x8000u | 0x4000u, 0);
        }

        void Button(int button, bool down)
        {
            uint flags;
            int data = 0;
            switch (button)
            {
                case 1: flags = down ? 0x8u : 0x10u; break;
                case 2: flags = down ? 0x20u : 0x40u; break;
                case 3: flags = down ? 0x80u : 0x100u; data = 1; break;
                case 4: flags = down ? 0x80u : 0x100u; data = 2; break;
                default: flags = down ? 0x2u : 0x4u; break;
            }
            if (down) heldButtons.Add(button);
            else if (!heldButtons.Remove(button)) return;
            MouseInput(0, 0, flags, data);
        }

        void Key(uint vk, int scan, int flags)
        {
            bool up = (flags & 1) != 0, extended = (flags & 2) != 0;
            if (up)
            {
                int count;
                if (!heldKeys.TryGetValue(vk, out count)) return;
                heldKeys.Remove(vk);
            }
            else
            {
                if (!active && !heldKeys.ContainsKey(vk)) return;
                heldKeys[vk] = scan | (extended ? 0x10000 : 0);
            }
            KeyInput(vk, scan, extended, up);
        }

        static void KeyInput(uint vk, int scan, bool extended, bool up)
        {
            var input = new Native.INPUT { Type = 1 };
            bool byVk = scan == 0 || vk == 0x13 || vk == 0x90 || (vk >= 0xA6 && vk <= 0xB7);
            input.U.Key = new Native.KEYBDINPUT
            {
                Vk = byVk ? (ushort)vk : (ushort)0,
                Scan = (ushort)scan,
                Flags = (byVk ? 0u : 0x8u) | (extended ? 0x1u : 0u) | (up ? 0x2u : 0u)
            };
            Native.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        static void MouseInput(int x, int y, uint flags, int data)
        {
            var input = new Native.INPUT { Type = 0 };
            input.U.Mouse = new Native.MOUSEINPUT { Dx = x, Dy = y, Flags = flags, Data = unchecked((uint)data) };
            Native.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        void ReleaseHeld()
        {
            foreach (int button in new List<int>(heldButtons)) Button(button, false);
            foreach (var key in new List<KeyValuePair<uint, int>>(heldKeys))
                KeyInput(key.Key, key.Value & 0xFFFF, (key.Value & 0x10000) != 0, true);
            heldKeys.Clear();
        }

        void Refresh()
        {
            if ((DateTime.UtcNow - monitorsAt).TotalSeconds < 2 && monitors.Count > 0) return;
            var list = new List<Rectangle>();
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr handle, IntPtr dc, ref Native.RECT r, IntPtr data) =>
            {
                var info = new Native.MONITORINFO { Size = Marshal.SizeOf(typeof(Native.MONITORINFO)) };
                if (Native.GetMonitorInfo(handle, ref info))
                    list.Add(Rectangle.FromLTRB(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom));
                return true;
            }, IntPtr.Zero);
            monitors = list;
            monitorsAt = DateTime.UtcNow;
        }

        bool MonitorAt(Point pt, out Rectangle found)
        {
            foreach (var m in monitors)
                if (m.Contains(pt)) { found = m; return true; }
            found = Rectangle.Empty;
            double best = double.MaxValue;
            foreach (var m in monitors)
            {
                double dx = pt.X < m.Left ? m.Left - pt.X : pt.X >= m.Right ? pt.X - m.Right + 1 : 0;
                double dy = pt.Y < m.Top ? m.Top - pt.Y : pt.Y >= m.Bottom ? pt.Y - m.Bottom + 1 : 0;
                double d = dx * dx + dy * dy;
                if (d < best) { best = d; found = m; }
            }
            return false;
        }

        bool Neighbour(Rectangle m, int which, Point pt)
        {
            foreach (var o in monitors)
            {
                if (o == m) continue;
                switch (which)
                {
                    case 0: if (o.Left == m.Right && o.Top <= pt.Y && o.Bottom > pt.Y) return true; break;
                    case 1: if (o.Right == m.Left && o.Top <= pt.Y && o.Bottom > pt.Y) return true; break;
                    case 2: if (o.Bottom == m.Top && o.Left <= pt.X && o.Right > pt.X) return true; break;
                    case 3: if (o.Top == m.Bottom && o.Left <= pt.X && o.Right > pt.X) return true; break;
                }
            }
            return false;
        }

        void HideCursor()
        {
            if (Hidden) return;
            var and = new byte[128];
            for (int i = 0; i < and.Length; i++) and[i] = 0xFF;
            IntPtr blank = Native.CreateCursor(Native.GetModuleHandle(null), 0, 0, 32, 32, and, new byte[128]);
            if (blank == IntPtr.Zero) return;
            Hidden = true;
            foreach (uint id in CursorIds) Native.SetSystemCursor(Native.CopyIcon(blank), id);
            Native.DestroyCursor(blank);
        }

        static void ShowCursor()
        {
            if (!Hidden) return;
            Native.SystemParametersInfo(0x57, 0, IntPtr.Zero, 0);
            Hidden = false;
        }

        static bool Hidden
        {
            get
            {
                try { using (var key = Registry.CurrentUser.OpenSubKey(Settings.Key)) return key != null && (key.GetValue("CursorHidden") as int? ?? 0) != 0; }
                catch { return false; }
            }
            set
            {
                try { using (var key = Registry.CurrentUser.CreateSubKey(Settings.Key)) key.SetValue("CursorHidden", value ? 1 : 0, RegistryValueKind.DWord); }
                catch { }
            }
        }

        public static void RestoreCursor()
        {
            ShowCursor();
        }

        public void Dispose()
        {
            Stop();
            ShowCursor();
            if (invoker != null)
            {
                try { invoker.BeginInvoke(new Action(Application.ExitThread)); } catch { }
            }
        }
    }
}