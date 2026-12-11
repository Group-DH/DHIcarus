/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class Dock : LayeredForm
    {
        public const int Reserve = 44;
        const float Tile = 32, Near = 40, Big = 48, Room = 64;
        const int Callback = 0x8000 + 0x448;

        readonly List<string> pins;
        readonly DockItem start = new DockItem { Kind = DockKind.Start, Key = "start" };
        readonly DhMenu menu = new DhMenu();
        readonly Font tipFont = Theme.UiFont(12.5f), timeFont = Theme.SemiboldFont(12.5f), dateFont = Theme.UiFont(11f), letterFont = Theme.SemiboldFont(15f), badgeFont = Theme.SemiboldFont(10.5f);
        List<DockItem> items = new List<DockItem>();
        DockItem hovered;
        string zone;
        Rectangle area;
        RectangleF bar, tray, clock;
        bool dirty = true, stale, registered, appbarFullscreen, muted, probing;
        uint shellMessage, taskbarCreated;
        double sinceReload, sinceMail = 9, sinceStatus = 9, sinceWifi = 99;
        int unread, notices, volume = -1, signal = -1;
        string ssid, shellOpen;
        NetKind net = NetKind.Wired;
        PowerStatus power;

        public event Action TurnOff, IcarusClicked;

        public Dock()
        {
            pins = DockItems.LoadPins();
            Reload();
            Place();
            menu.Opening += (s, e) => { LayeredForm.Paused = true; };
            menu.Closed += (s, e) => { LayeredForm.Paused = false; dirty = true; };
            Flyout.StateChanged += FlyoutChanged;
        }

        void FlyoutChanged()
        {
            dirty = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            shellMessage = Native.RegisterWindowMessage("SHELLHOOK");
            taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
            Native.RegisterShellHookWindow(Handle);
            RegisterBar();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Flyout.StateChanged -= FlyoutChanged;
            Flyout.CloseAll();
            Native.DeregisterShellHookWindow(Handle);
            if (registered)
            {
                var data = AppBar();
                Native.SHAppBarMessage(1, ref data);
                registered = false;
            }
            menu.Dispose();
            base.OnFormClosed(e);
        }

        Native.APPBARDATA AppBar()
        {
            return new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = Handle };
        }

        void RegisterBar()
        {
            if (!IsHandleCreated) return;
            var data = AppBar();
            data.uCallbackMessage = Callback;
            Native.SHAppBarMessage(0, ref data);
            registered = true;
            PositionBar();
        }

        void PositionBar()
        {
            if (!registered) return;
            var screen = Screen.PrimaryScreen.Bounds;
            var data = AppBar();
            data.uEdge = 3;
            data.rc = new Native.RECT { Left = screen.Left, Right = screen.Right, Top = screen.Bottom - Theme.S(Reserve), Bottom = screen.Bottom };
            Native.SHAppBarMessage(2, ref data);
            data.rc.Top = data.rc.Bottom - Theme.S(Reserve);
            Native.SHAppBarMessage(3, ref data);
        }

        void Place()
        {
            var screen = Screen.PrimaryScreen.Bounds;
            int h = Theme.S(Reserve + Room);
            area = new Rectangle(screen.Left, screen.Bottom - h, screen.Width, h);
            Allocate(area.Width, area.Height);
            Bounds = area;
            dirty = true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Callback)
            {
                int code = m.WParam.ToInt32();
                if (code == 1) PositionBar();
                else if (code == 2) appbarFullscreen = m.LParam != IntPtr.Zero;
            }
            else if (shellMessage != 0 && m.Msg == shellMessage)
            {
                int code = m.WParam.ToInt32() & 0x7FFF;
                if (code == 1 || code == 2 || code == 4 || code == 6) stale = true;
            }
            else if (taskbarCreated != 0 && m.Msg == taskbarCreated)
            {
                Taskbar.Hide();
                registered = false;
                RegisterBar();
            }
            else if (m.Msg == 0x7E)
            {
                Place();
                PositionBar();
            }
            base.WndProc(ref m);
        }

        void Reload()
        {
            var fresh = DockItems.Build(pins);
            foreach (var item in fresh)
            {
                var old = items.FirstOrDefault(i => i.Key == item.Key);
                item.Size = old != null ? old.Size : Tile;
                item.Icon = old != null && old.Icon != null ? old.Icon : DockItems.IconOf(item);
            }
            if (hovered != null && hovered.Kind == DockKind.App) hovered = fresh.FirstOrDefault(i => i.Key == hovered.Key);
            items = fresh;
            stale = false;
            sinceReload = 0;
            dirty = true;
        }

        List<DockItem> Row()
        {
            var row = new List<DockItem> { start };
            row.AddRange(items);
            return row;
        }

        public void Step(double dt, bool check, bool fullscreen)
        {
            if (IsDisposed) return;
            sinceReload += dt;
            if (check)
            {
                Taskbar.KeepHidden();
                bool show = !fullscreen && !appbarFullscreen;
                if (show != Visible)
                {
                    if (show) { Show(); dirty = true; }
                    else Hide();
                }
                Poll();
                if (sinceReload >= 2) stale = true;
                KeepOnTop();
                dirty = true;
            }
            if (stale && sinceReload >= 0.25) Reload();
            var row = Row();
            int at = hovered == null ? -1 : row.IndexOf(hovered);
            for (int i = 0; i < row.Count; i++)
            {
                int d = at < 0 ? 9 : Math.Abs(at - i);
                float target = d == 0 ? Big : d == 1 ? Near : Tile;
                var item = row[i];
                if (Math.Abs(item.Size - target) < 0.05f) continue;
                item.Size += (target - item.Size) * (float)Math.Min(1, dt * 16);
                if (Math.Abs(item.Size - target) < 0.3f) item.Size = target;
                dirty = true;
            }
            if (dirty && Visible)
            {
                dirty = false;
                Render();
            }
        }

        void Poll()
        {
            volume = Hardware.Volume(out muted);
            sinceMail += 1;
            if (sinceMail >= 5)
            {
                sinceMail = 0;
                var mail = GroupStatus.Mail();
                unread = mail != null && mail.Fresh ? mail.Unread : 0;
                notices = Notices.Collect(mail, OpenDh, OpenApps).Count;
            }
            sinceStatus += 1;
            if (sinceStatus >= 5)
            {
                sinceStatus = 0;
                var kind = Hardware.Network();
                if (kind != net) sinceWifi = 99;
                net = kind;
                power = Hardware.Power;
            }
            sinceWifi += 1;
            if (net == NetKind.Wifi && sinceWifi >= 30 && !probing)
            {
                probing = true;
                sinceWifi = 0;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string name;
                    int strength;
                    Hardware.Wifi(out name, out strength);
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            ssid = name;
                            signal = strength;
                            probing = false;
                            dirty = true;
                        }));
                    }
                    catch { probing = false; }
                });
            }
        }

        static CultureInfo Culture
        {
            get
            {
                switch (Settings.Language)
                {
                    case "nl": return new CultureInfo("nl-BE");
                    case "fr": return new CultureInfo("fr-BE");
                    case "de": return new CultureInfo("de-DE");
                    default: return new CultureInfo("en-GB");
                }
            }
        }

        Color BarColor
        {
            get { return Theme.Dark ? Color.FromArgb(22, 26, 34) : Color.FromArgb(243, 245, 248); }
        }

        Color Edge
        {
            get { return Theme.Dark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(28, 15, 23, 42); }
        }

        Color Press
        {
            get { return Theme.Dark ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(16, 15, 23, 42); }
        }

        void Render()
        {
            var g = Gfx;
            if (g == null) return;
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            start.Name = "Start";

            float d = Theme.Dpi, gap = Theme.S(6);
            bar = new RectangleF(0, area.Height - Theme.S(Reserve), area.Width, Theme.S(Reserve));
            using (var b = new SolidBrush(BarColor)) g.FillRectangle(b, bar);
            using (var p = new Pen(Edge, 1)) g.DrawLine(p, 0, bar.Y + 0.5f, area.Width, bar.Y + 0.5f);

            var row = Row();
            float width = row.Sum(i => i.Size * d) + gap * (row.Count - 1);
            float x = (float)Math.Round((area.Width - width) / 2), bottom = bar.Bottom - Theme.S(7);
            IntPtr foreground = Native.GetForegroundWindow();
            foreach (var item in row)
            {
                DrawItem(g, item, x, bottom, gap, foreground);
                x += item.Size * d + gap;
            }

            DrawStatus(g);
            if (hovered != null) Tip(g, hovered.Name, hovered.Box);
            else if (zone == "tray" && !Flyout.IsOpen("quick")) Tip(g, TrayText(), tray);
            else if (zone == "clock" && !Flyout.IsOpen("clock")) Tip(g, Capital(DateTime.Now.ToString(Settings.Language == "de" ? "dddd, d. MMMM yyyy" : "dddd d MMMM yyyy", Culture)), clock);
            Blit(area.X, area.Y);
        }

        static string Capital(string s)
        {
            return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);
        }

        string TrayText()
        {
            string network = net == NetKind.Offline ? Settings.T("No internet", "Geen internet", "Pas d'internet", "Kein Internet") : net == NetKind.Wired ? "Ethernet" : "Wi-Fi" + (string.IsNullOrEmpty(ssid) ? "" : ": " + ssid);
            string sound = volume < 0 ? "" : muted ? Settings.T("Muted", "Gedempt", "Muet", "Stumm") : Settings.T("Volume ", "Volume ", "Volume ", "Lautstärke ") + volume + "%";
            string text = network + (sound.Length > 0 ? " · " + sound : "");
            if (Hardware.HasBattery(power)) text += " · " + (int)Math.Round(power.BatteryLifePercent * 100) + "%";
            return text;
        }

        void DrawStatus(Graphics g)
        {
            var now = DateTime.Now;
            string time = now.ToString("HH:mm"), date = now.ToString("ddd d MMM", Culture).Replace(".", "");
            var timeSize = g.MeasureString(time, timeFont, PointF.Empty, StringFormat.GenericTypographic);
            var dateSize = g.MeasureString(date, dateFont, PointF.Empty, StringFormat.GenericTypographic);
            float clockWidth = Math.Max(timeSize.Width, dateSize.Width);
            float badge = notices > 0 ? Theme.S(18) : 0;
            float inset = Theme.S(4), side = Theme.S(10);
            float clockBox = clockWidth + side * 2 + (badge > 0 ? badge + Theme.S(8) : 0);
            clock = new RectangleF(area.Width - Theme.S(6) - clockBox, bar.Y + inset, clockBox, bar.Height - inset * 2);
            if (zone == "clock" || Flyout.IsOpen("clock")) Theme.FillRounded(g, Press, clock, Theme.S(6));
            float textRight = clock.X + side + clockWidth;
            float textTop = bar.Y + (bar.Height - timeSize.Height - dateSize.Height) / 2;
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(time, timeFont, b, textRight - timeSize.Width, textTop, StringFormat.GenericTypographic);
            using (var b = new SolidBrush(Theme.Muted)) g.DrawString(date, dateFont, b, textRight - dateSize.Width, textTop + timeSize.Height, StringFormat.GenericTypographic);
            if (badge > 0)
            {
                var circle = new RectangleF(clock.Right - side - badge, bar.Y + (bar.Height - badge) / 2, badge, badge);
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, circle);
                string count = notices > 9 ? "9+" : notices.ToString();
                var size = g.MeasureString(count, badgeFont, PointF.Empty, StringFormat.GenericTypographic);
                g.DrawString(count, badgeFont, Brushes.White, circle.X + (badge - size.Width) / 2, circle.Y + (badge - size.Height) / 2, StringFormat.GenericTypographic);
            }

            bool battery = Hardware.HasBattery(power);
            int icons = battery ? 3 : 2;
            float iconSize = Theme.S(17), iconGap = Theme.S(10);
            float trayWidth = icons * iconSize + (icons - 1) * iconGap + side * 2;
            tray = new RectangleF(clock.X - Theme.S(2) - trayWidth, clock.Y, trayWidth, clock.Height);
            if (zone == "tray" || Flyout.IsOpen("quick")) Theme.FillRounded(g, Press, tray, Theme.S(6));
            float x = tray.X + side, iy = bar.Y + (bar.Height - iconSize) / 2;
            var color = Theme.Text;
            string network = net == NetKind.Offline ? "offline" : net == NetKind.Wired ? "wired" : "wifi";
            Glyphs.Draw(g, network, new RectangleF(x, iy, iconSize, iconSize), color, Glyphs.WifiLevel(signal));
            x += iconSize + iconGap;
            Glyphs.Draw(g, "volume", new RectangleF(x, iy, iconSize, iconSize), color, volume < 0 ? 3 : Glyphs.VolumeLevel(volume, muted));
            x += iconSize + iconGap;
            if (battery) Glyphs.Draw(g, "battery", new RectangleF(x, iy, iconSize, iconSize), color, (int)Math.Round(power.BatteryLifePercent * 100));
        }

        void DrawItem(Graphics g, DockItem item, float x, float bottom, float gap, IntPtr foreground)
        {
            float s = item.Size * Theme.Dpi;
            var r = new RectangleF(x, bottom - s, s, s);
            item.Box = new RectangleF(x - gap / 2, Math.Min(r.Top, bar.Top), s + gap, bar.Bottom - Math.Min(r.Top, bar.Top));
            float radius = s * 0.24f;
            if (item.Kind == DockKind.Start)
            {
                Theme.FillRounded(g, Theme.Brand, r, radius);
                Glyphs.Draw(g, "start", Inset(r, 0.2f), Color.White);
            }
            else if (item.Dh != null && item.Dh.Logo != null)
            {
                g.DrawImage(item.Dh.Logo, r);
            }
            else
            {
                Theme.FillRounded(g, Theme.Dark ? Color.FromArgb(31, 36, 48) : Color.White, r, radius);
                Theme.StrokeRounded(g, Theme.Dark ? Color.FromArgb(52, 58, 72) : Color.FromArgb(222, 227, 234), RectangleF.Inflate(r, -0.5f, -0.5f), radius, 1);
                if (item.Icon != null) g.DrawImage(item.Icon, Inset(r, 0.15f));
                else
                {
                    string letter = string.IsNullOrEmpty(item.Name) ? "?" : item.Name.Substring(0, 1).ToUpperInvariant();
                    var size = g.MeasureString(letter, letterFont);
                    using (var b = new SolidBrush(Theme.Brand)) g.DrawString(letter, letterFont, b, r.X + (s - size.Width) / 2, r.Y + (s - size.Height) / 2);
                }
            }
            if (item.Running)
            {
                bool active = item.Windows.Contains(foreground);
                float dot = Theme.S(3.5), w = active ? Theme.S(11) : dot, y = bottom + Theme.S(2);
                Theme.FillRounded(g, active ? Theme.Brand : Theme.Muted, new RectangleF(x + (s - w) / 2, y, w, dot), dot / 2);
            }
            if (item.Dh != null && item.Dh.Name == "DHMail" && unread > 0)
            {
                string text = unread > 99 ? "99+" : unread.ToString();
                var size = g.MeasureString(text, badgeFont, PointF.Empty, StringFormat.GenericTypographic);
                float h = Theme.S(16), w = Math.Max(h, size.Width + Theme.S(8));
                var badge = new RectangleF(r.Right - w + Theme.S(5), r.Top - Theme.S(5), w, h);
                Theme.FillRounded(g, Color.FromArgb(220, 38, 38), badge, h / 2);
                g.DrawString(text, badgeFont, Brushes.White, badge.X + (w - size.Width) / 2, badge.Y + (h - size.Height) / 2, StringFormat.GenericTypographic);
            }
        }

        static RectangleF Inset(RectangleF r, float amount)
        {
            return RectangleF.Inflate(r, -r.Width * amount, -r.Height * amount);
        }

        void Tip(Graphics g, string text, RectangleF anchor)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (text.Length > 60) text = text.Substring(0, 59) + "…";
            var size = g.MeasureString(text, tipFont, PointF.Empty, StringFormat.GenericTypographic);
            float h = Theme.S(26), w = size.Width + Theme.S(20);
            float top = Math.Min(anchor.Top, bar.Top) - h - Theme.S(8);
            float left = Math.Max(Theme.S(4), Math.Min(area.Width - w - Theme.S(4), anchor.X + anchor.Width / 2 - w / 2));
            var r = new RectangleF(left, top, w, h);
            Theme.FillRounded(g, Theme.Dark ? Color.FromArgb(229, 231, 235) : Color.FromArgb(15, 23, 42), r, Theme.S(8));
            using (var b = new SolidBrush(Theme.Dark ? Color.FromArgb(15, 23, 42) : Color.White))
                g.DrawString(text, tipFont, b, r.X + Theme.S(10), r.Y + (h - size.Height) / 2, StringFormat.GenericTypographic);
        }

        DockItem Hit(Point p)
        {
            foreach (var item in Row())
                if (item.Box.Contains(p)) return item;
            return null;
        }

        string ZoneAt(Point p)
        {
            return tray.Contains(p) ? "tray" : clock.Contains(p) ? "clock" : null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = Hit(e.Location);
            if (hit != hovered) { hovered = hit; dirty = true; }
            string now = hit == null ? ZoneAt(e.Location) : null;
            if (now != zone) { zone = now; dirty = true; }
            Cursor = hit != null || now != null ? DhCursors.Pointer : DhCursors.Auto;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = null;
            zone = null;
            dirty = true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!tray.Contains(e.Location) || volume < 0) return;
            Hardware.SetVolume(volume + (e.Delta > 0 ? 2 : -2));
            volume = Hardware.Volume(out muted);
            dirty = true;
        }

        static readonly HashSet<string> ShellHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "explorer", "ShellExperienceHost", "ShellHost", "StartMenuExperienceHost", "SearchHost", "SearchApp" };
        static readonly HashSet<string> Folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CabinetWClass", "ExploreWClass", "Progman", "WorkerW" };

        string ShellFlyout()
        {
            IntPtr foreground = Native.GetForegroundWindow();
            if (foreground == IntPtr.Zero || foreground == Handle) return null;
            uint pid;
            Native.GetWindowThreadProcessId(foreground, out pid);
            string name;
            try
            {
                using (var process = Process.GetProcessById((int)pid)) name = process.ProcessName;
            }
            catch
            {
                return null;
            }
            if (!ShellHosts.Contains(name)) return null;
            if (string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase))
            {
                var kind = new StringBuilder(256);
                Native.GetClassName(foreground, kind, kind.Capacity);
                if (Folders.Contains(kind.ToString())) return null;
            }
            return name;
        }

        void DismissShell()
        {
            Native.SetForegroundWindow(Handle);
            if (Native.GetForegroundWindow() == Handle) return;
            Native.keybd_event(0x12, 0, 0, UIntPtr.Zero);
            Native.keybd_event(0x12, 0, 2, UIntPtr.Zero);
            Native.SetForegroundWindow(Handle);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            shellOpen = ShellFlyout();
            if (shellOpen != null) DismissShell();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            string shell = shellOpen;
            shellOpen = null;
            var hit = Hit(e.Location);
            string where = hit == null ? ZoneAt(e.Location) : null;
            if (e.Button == MouseButtons.Left)
            {
                if (where == "tray") OpenQuick();
                else if (where == "clock") OpenClock();
                else
                {
                    Flyout.CloseAll();
                    bool startWasOpen = shell != null && (shell.StartsWith("StartMenu", StringComparison.OrdinalIgnoreCase) || shell.StartsWith("Search", StringComparison.OrdinalIgnoreCase));
                    if (hit != null && !(hit.Kind == DockKind.Start && startWasOpen)) Open(hit);
                }
            }
            else if (e.Button == MouseButtons.Middle && hit != null && hit.Kind == DockKind.App && !hit.IsIcarus) DockItems.Start(hit);
            else if (e.Button == MouseButtons.Right && (hit != null || bar.Contains(e.Location)))
            {
                Flyout.CloseAll();
                ShowMenu(hit);
            }
            stale = true;
        }

        void OpenQuick()
        {
            if (Flyout.Toggle("quick")) return;
            var panel = new QuickPanel();
            panel.VolumeChanged += () => { volume = Hardware.Volume(out muted); dirty = true; };
            panel.Present();
        }

        void OpenClock()
        {
            if (Flyout.Toggle("clock")) return;
            new ClockPanel(OpenDh, OpenApps).Present();
        }

        void OpenApps()
        {
            if (IcarusClicked != null) IcarusClicked();
        }

        void OpenDh(string name, string args)
        {
            var app = Apps.All.FirstOrDefault(a => a.Name == name);
            if (app == null) return;
            if (args == null)
            {
                var running = items.FirstOrDefault(i => i.Dh == app && i.Running);
                if (running != null)
                {
                    DockItems.Activate(running);
                    return;
                }
            }
            Apps.Detect(app);
            if (!app.IsInstalled)
            {
                OpenApps();
                return;
            }
            try { Process.Start(new ProcessStartInfo(app.Exe, args ?? "") { UseShellExecute = true }); } catch { }
        }

        void Open(DockItem item)
        {
            switch (item.Kind)
            {
                case DockKind.Start: DockItems.Press(0x5B); break;
                default:
                    if (item.IsIcarus) OpenApps();
                    else DockItems.Activate(item);
                    break;
            }
        }

        void ShowMenu(DockItem hit)
        {
            var old = new ToolStripItem[menu.Items.Count];
            menu.Items.CopyTo(old, 0);
            menu.Items.Clear();
            foreach (var item in old) item.Dispose();
            menu.Restyle();
            if (hit != null && hit.Kind == DockKind.App && !hit.IsIcarus)
            {
                if (hit.Launch != null || hit.Target != null)
                    menu.Add(hit.Running ? Settings.T("New window", "Nieuw venster", "Nouvelle fenêtre", "Neues Fenster") : Settings.T("Open", "Openen", "Ouvrir", "Öffnen"), "plus", () => DockItems.Start(hit));
                if (hit.Pinned)
                    menu.Add(Settings.T("Unpin from the dock", "Losmaken van het dock", "Détacher du dock", "Vom Dock lösen"), "close", () => { pins.RemoveAll(p => p == hit.Launch); DockItems.SavePins(pins); stale = true; });
                else if (hit.Target != null)
                    menu.Add(Settings.T("Pin to the dock", "Vastmaken aan het dock", "Épingler au dock", "Am Dock anheften"), "dock", () => { pins.Add(hit.Target); DockItems.SavePins(pins); stale = true; });
                if (hit.Running)
                    menu.AddDanger(hit.Windows.Count > 1 ? Settings.T("Close all windows", "Alle vensters sluiten", "Fermer toutes les fenêtres", "Alle Fenster schließen") : Settings.T("Close window", "Venster sluiten", "Fermer la fenêtre", "Fenster schließen"), "close", () => DockItems.CloseAll(hit));
                menu.AddSeparator();
            }
            menu.Add(Settings.T("Task Manager", "Taakbeheer", "Gestionnaire des tâches", "Task-Manager"), "apps", () => DockItems.Run("taskmgr.exe"));
            menu.Add(Settings.T("Back to the Windows taskbar", "Terug naar de Windows-taakbalk", "Revenir à la barre des tâches", "Zurück zur Windows-Taskleiste"), "power", () => { if (TurnOff != null) TurnOff(); });
            menu.Show(Cursor.Position);
        }
    }
}