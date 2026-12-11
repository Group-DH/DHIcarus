/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class Ledge
    {
        public IntPtr Hwnd;
        public int Y, Left, Right;
        public Rectangle Window;

        public Ledge Moved(Rectangle now)
        {
            int dx = now.Left - Window.Left;
            return new Ledge
            {
                Hwnd = Hwnd,
                Y = now.Top,
                Left = Math.Max(now.Left, Left + dx),
                Right = Math.Min(now.Right, Right + dx),
                Window = now
            };
        }

        public bool LeftCorner { get { return Math.Abs(Left - Window.Left) <= 1; } }
        public bool RightCorner { get { return Math.Abs(Right - Window.Right) <= 1; } }
    }

    static class Surfaces
    {
        static readonly uint Pid = (uint)Process.GetCurrentProcess().Id;
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow"
        };

        public static List<Ledge> Scan()
        {
            var windows = new List<KeyValuePair<IntPtr, Rectangle>>();
            Native.EnumWindows((hwnd, l) =>
            {
                Rectangle r;
                if (Candidate(hwnd, out r)) windows.Add(new KeyValuePair<IntPtr, Rectangle>(hwnd, r));
                return true;
            }, IntPtr.Zero);

            var ledges = new List<Ledge>();
            int room = (int)(90 * Theme.Dpi), min = (int)(44 * Theme.Dpi);
            for (int i = 0; i < windows.Count; i++)
            {
                var r = windows[i].Value;
                var screen = Screen.FromRectangle(r);
                if (OnKeyboard(screen)) continue;
                var area = screen.WorkingArea;
                int y = r.Top;
                if (y - room < area.Top || y > area.Bottom - 30) continue;
                var parts = new List<int[]> { new[] { Math.Max(r.Left, area.Left), Math.Min(r.Right, area.Right) } };
                for (int j = 0; j < i && parts.Count > 0; j++)
                {
                    var o = windows[j].Value;
                    if (o.Top > y + 2 || o.Bottom < y - 2) continue;
                    parts = Cut(parts, o.Left, o.Right);
                }
                foreach (var p in parts)
                    if (p[1] - p[0] >= min)
                        ledges.Add(new Ledge { Hwnd = windows[i].Key, Y = y, Left = p[0], Right = p[1], Window = r });
            }
            return ledges;
        }

        static List<int[]> Cut(List<int[]> parts, int left, int right)
        {
            var result = new List<int[]>();
            foreach (var p in parts)
            {
                if (right <= p[0] || left >= p[1]) { result.Add(p); continue; }
                if (left > p[0]) result.Add(new[] { p[0], left });
                if (right < p[1]) result.Add(new[] { right, p[1] });
            }
            return result;
        }

        static bool Candidate(IntPtr hwnd, out Rectangle r)
        {
            r = Rectangle.Empty;
            if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return false;
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == Pid) return false;
            int ex = Native.GetWindowLong(hwnd, -20);
            if ((ex & (0x20 | 0x80 | 0x08000000)) != 0) return false;
            var name = new StringBuilder(64);
            Native.GetClassName(hwnd, name, name.Capacity);
            if (Skip.Contains(name.ToString())) return false;
            if (!TryBounds(hwnd, out r)) return false;
            return r.Width >= 120 && r.Height >= 60;
        }

        static Rectangle keyboard;
        static int keyboardFloor, keyboardSeen;

        public static Rectangle Area(Screen screen)
        {
            var area = screen.WorkingArea;
            if (!OnKeyboard(screen) || keyboardFloor <= area.Top) return area;
            return Rectangle.FromLTRB(area.Left, area.Top, area.Right, Math.Min(area.Bottom, keyboardFloor));
        }

        static bool OnKeyboard(Screen screen)
        {
            FindKeyboard();
            return keyboardFloor > 0 && Screen.FromRectangle(keyboard).DeviceName == screen.DeviceName;
        }

        static void FindKeyboard()
        {
            int now = Environment.TickCount;
            if (keyboardSeen != 0 && unchecked(now - keyboardSeen) < 300) return;
            keyboardSeen = now == 0 ? 1 : now;
            keyboardFloor = 0;
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, null, "DHKeyboard")) != IntPtr.Zero)
            {
                int share = (int)Native.GetProp(h, "DHKeyboard.Floor");
                Rectangle r;
                if (share <= 0 || !TryBounds(h, out r)) continue;
                keyboard = r;
                keyboardFloor = r.Top + (int)((long)r.Height * (share - 1) / 10000);
                return;
            }
        }

        public static bool TryBounds(IntPtr hwnd, out Rectangle r)
        {
            r = Rectangle.Empty;
            if (!Native.IsWindow(hwnd) || !Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return false;
            int cloaked;
            if (Native.DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            Native.RECT rc;
            if (Native.DwmGetWindowAttribute(hwnd, 9, out rc, 16) != 0 && !Native.GetWindowRect(hwnd, out rc)) return false;
            r = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);
            return r.Width > 0 && r.Height > 0;
        }
    }
}