/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class Dock : LayeredForm
    {
        public const int Reserve = 44;
        const float Tile = 32, Near = 40, Big = 48, Bar = 40, Gutter = 4, Room = 64;
        const int Callback = 0x8000 + 0x448;

        readonly List<string> pins;
        readonly DockItem start = new DockItem { Kind = DockKind.Start, Key = "start" };
        readonly DockItem trash = new DockItem { Kind = DockKind.Trash, Key = "trash" };
        readonly DhMenu menu = new DhMenu();
        readonly Font tipFont = Theme.UiFont(12.5f), timeFont = Theme.SemiboldFont(12.5f), dateFont = Theme.UiFont(11f), letterFont = Theme.SemiboldFont(15f);
        List<DockItem> items = new List<DockItem>();
        DockItem hovered;
        Rectangle area;
        RectangleF bar, tray, clock;
        bool dirty = true, stale, registered, appbarFullscreen, online = true;
        uint shellMessage, taskbarCreated;
        double sinceReload, sinceMail, sinceStatus = 9;
        int unread;
        PowerStatus power;

        public event Action TurnOff, IcarusClicked;

        public Dock()
        {
            pins = DockItems.LoadPins();
            Reload();
            Place();
            menu.Opening += (s, e) => { LayeredForm.Paused = true; };
            menu.Closed += (s, e) => { LayeredForm.Paused = false; dirty = true; };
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
                sinceMail += 1;
                if (sinceMail >= 5)
                {
                    sinceMail = 0;
                    var mail = GroupStatus.Mail();
                    unread = mail != null && mail.Fresh ? mail.Unread : 0;
                }
                sinceStatus += 1;
                if (sinceStatus >= 5)
                {
                    sinceStatus = 0;
                    try { online = NetworkInterface.GetIsNetworkAvailable(); } catch { online = true; }
                    power = SystemInformation.PowerStatus;
                }
                if (sinceReload >= 2) stale = true;
                KeepOnTop();
                dirty = true;
            }
            if (stale && sinceReload >= 0.25) Reload();
            var row = Row();
            row.Add(trash);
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

        bool HasBattery
        {
            get { return power != null && (power.BatteryChargeStatus & (BatteryChargeStatus.NoSystemBattery | BatteryChargeStatus.Unknown)) == 0; }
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
            trash.Name = Settings.T("Recycle Bin", "Prullenbak", "Corbeille", "Papierkorb");
            start.Name = "Start";

            var row = Row();
            float pad = Theme.S(8), gap = Theme.S(7), line = Theme.S(1), d = Theme.Dpi;
            var now = DateTime.Now;
            string time = now.ToString("HH:mm"), date = now.ToString("ddd d MMM", Culture).Replace(".", "");
            var timeSize = g.MeasureString(time, timeFont, PointF.Empty, StringFormat.GenericTypographic);
            var dateSize = g.MeasureString(date, dateFont, PointF.Empty, StringFormat.GenericTypographic);
            float clockWidth = Math.Max(timeSize.Width, dateSize.Width);
            int icons = HasBattery ? 3 : 2;
            float iconSize = Theme.S(17), iconGap = Theme.S(10);
            float trayWidth = icons * iconSize + (icons - 1) * iconGap;
            float width = pad * 2 + row.Sum(i => i.Size * d) + gap * (row.Count - 1) + (gap * 2 + line) * 2 + trash.Size * d + trayWidth + iconGap + clockWidth + Theme.S(4);
            bar = new RectangleF((float)Math.Round((area.Width - width) / 2), area.Height - Theme.S(Gutter) - Theme.S(Bar), (float)Math.Round(width), Theme.S(Bar));

            for (int i = 6; i >= 1; i--)
            {
                var shadow = RectangleF.Inflate(bar, i * d, i * d);
                shadow.Offset(0, 2 * d);
                Theme.FillRounded(g, Color.FromArgb(Theme.Dark ? 16 : 7, 0, 0, 0), shadow, Theme.S(13) + i * d);
            }
            Theme.FillRounded(g, Theme.Dark ? Color.FromArgb(244, 22, 26, 34) : Color.FromArgb(246, 255, 255, 255), bar, Theme.S(13));
            Theme.StrokeRounded(g, Color.FromArgb(Theme.Dark ? 40 : 30, Theme.Dark ? 255 : 15, Theme.Dark ? 255 : 23, Theme.Dark ? 255 : 42), RectangleF.Inflate(bar, -0.5f, -0.5f), Theme.S(13), 1);

            IntPtr foreground = Native.GetForegroundWindow();
            float x = bar.X + pad, bottom = bar.Bottom - Theme.S(8);
            foreach (var item in row)
            {
                DrawItem(g, item, x, bottom, gap, foreground);
                x += item.Size * d + gap;
            }
            Separator(g, x);
            x += line + gap;
            DrawItem(g, trash, x, bottom, gap, foreground);
            x += trash.Size * d + gap;
            Separator(g, x);
            x += line + gap;

            float iy = bar.Y + (bar.Height - iconSize) / 2;
            tray = new RectangleF(x - Theme.S(4), bar.Y + Theme.S(4), trayWidth + Theme.S(8), bar.Height - Theme.S(8));
            var muted = Theme.Muted;
            Glyph(g, online ? "wifi" : "offline", new RectangleF(x, iy, iconSize, iconSize), muted);
            x += iconSize + iconGap;
            Glyph(g, "volume", new RectangleF(x, iy, iconSize, iconSize), muted);
            x += iconSize + iconGap;
            if (HasBattery)
            {
                Battery(g, new RectangleF(x, iy, iconSize, iconSize), muted, power.BatteryLifePercent);
                x += iconSize + iconGap;
            }
            float cx = x + clockWidth;
            clock = new RectangleF(x - Theme.S(4), bar.Y + Theme.S(4), clockWidth + Theme.S(8), bar.Height - Theme.S(8));
            float textTop = bar.Y + (bar.Height - timeSize.Height - dateSize.Height) / 2;
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(time, timeFont, b, cx - timeSize.Width, textTop, StringFormat.GenericTypographic);
            using (var b = new SolidBrush(muted)) g.DrawString(date, dateFont, b, cx - dateSize.Width, textTop + timeSize.Height, StringFormat.GenericTypographic);

            if (hovered != null) Tip(g, hovered);
            Blit(area.X, area.Y);
        }

        void Separator(Graphics g, float x)
        {
            using (var p = new Pen(Color.FromArgb(Theme.Dark ? 46 : 36, Theme.Dark ? 255 : 15, Theme.Dark ? 255 : 23, Theme.Dark ? 255 : 42), 1))
                g.DrawLine(p, x, bar.Y + Theme.S(9), x, bar.Bottom - Theme.S(9));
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
                Glyph(g, "start", Inset(r, 0.2f), Color.White);
            }
            else if (item.Dh != null && item.Dh.Logo != null)
            {
                g.DrawImage(item.Dh.Logo, r);
            }
            else
            {
                Theme.FillRounded(g, Theme.Dark ? Color.FromArgb(31, 36, 48) : Color.White, r, radius);
                Theme.StrokeRounded(g, Theme.Dark ? Color.FromArgb(52, 58, 72) : Color.FromArgb(222, 227, 234), RectangleF.Inflate(r, -0.5f, -0.5f), radius, 1);
                if (item.Kind == DockKind.Trash) Glyph(g, "trash", Inset(r, 0.22f), Theme.Brand);
                else if (item.Icon != null) g.DrawImage(item.Icon, Inset(r, 0.15f));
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
                float dot = Theme.S(4), w = active ? Theme.S(11) : dot, y = bottom + Theme.S(2.5);
                Theme.FillRounded(g, active ? Theme.Brand : Theme.Muted, new RectangleF(x + (s - w) / 2, y, w, dot), dot / 2);
            }
            if (item.Dh != null && item.Dh.Name == "DHMail" && unread > 0)
            {
                string text = unread > 99 ? "99+" : unread.ToString();
                using (var font = Theme.SemiboldFont(10f))
                {
                    var size = g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic);
                    float h = Theme.S(16), w = Math.Max(h, size.Width + Theme.S(8));
                    var badge = new RectangleF(r.Right - w + Theme.S(5), r.Top - Theme.S(5), w, h);
                    Theme.FillRounded(g, Color.FromArgb(220, 38, 38), badge, h / 2);
                    g.DrawString(text, font, Brushes.White, badge.X + (w - size.Width) / 2, badge.Y + (h - size.Height) / 2, StringFormat.GenericTypographic);
                }
            }
        }

        static RectangleF Inset(RectangleF r, float amount)
        {
            return RectangleF.Inflate(r, -r.Width * amount, -r.Height * amount);
        }

        void Tip(Graphics g, DockItem item)
        {
            string text = item.Name;
            if (string.IsNullOrEmpty(text)) return;
            if (text.Length > 48) text = text.Substring(0, 47) + "…";
            var size = g.MeasureString(text, tipFont, PointF.Empty, StringFormat.GenericTypographic);
            float h = Theme.S(26), w = size.Width + Theme.S(20);
            float top = item.Box.Top - h - Theme.S(8);
            float left = Math.Max(Theme.S(4), Math.Min(area.Width - w - Theme.S(4), item.Box.X + item.Box.Width / 2 - w / 2));
            var r = new RectangleF(left, top, w, h);
            Theme.FillRounded(g, Theme.Dark ? Color.FromArgb(229, 231, 235) : Color.FromArgb(15, 23, 42), r, Theme.S(8));
            using (var b = new SolidBrush(Theme.Dark ? Color.FromArgb(15, 23, 42) : Color.White))
                g.DrawString(text, tipFont, b, r.X + Theme.S(10), r.Y + (h - size.Height) / 2, StringFormat.GenericTypographic);
        }

        static void Battery(Graphics g, RectangleF box, Color color, float level)
        {
            var state = g.Save();
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            Theme.StrokeRounded(g, color, new RectangleF(2, 7, 18, 10), 2.5f, 1.8f);
            Theme.FillRounded(g, color, new RectangleF(4.5f, 9.5f, Math.Max(1.5f, 13 * Math.Max(0, Math.Min(1, level))), 5), 1);
            using (var p = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, 22, 10.5f, 22, 13.5f);
            g.Restore(state);
        }

        static void Glyph(Graphics g, string name, RectangleF box, Color color)
        {
            var state = g.Save();
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (var p = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(color))
            {
                switch (name)
                {
                    case "start":
                        g.DrawPolygon(p, Hexagon(12, 12, 9.4f));
                        g.FillPolygon(b, Hexagon(12, 12, 4.2f));
                        break;
                    case "trash":
                        g.DrawLine(p, 4, 7, 20, 7);
                        g.DrawLines(p, new[] { new PointF(9, 7), new PointF(9, 4.5f), new PointF(15, 4.5f), new PointF(15, 7) });
                        g.DrawLines(p, new[] { new PointF(6, 7), new PointF(7, 20), new PointF(17, 20), new PointF(18, 7) });
                        g.DrawLine(p, 10, 11, 10, 16.5f);
                        g.DrawLine(p, 14, 11, 14, 16.5f);
                        break;
                    case "wifi":
                    case "offline":
                        g.DrawArc(p, 2, 9, 20, 20, 225, 90);
                        g.DrawArc(p, 5.5f, 12.5f, 13, 13, 225, 90);
                        g.DrawArc(p, 9, 16, 6, 6, 225, 90);
                        g.FillEllipse(b, 11, 18, 2, 2);
                        if (name == "offline") g.DrawLine(p, 4, 4, 20, 20);
                        break;
                    case "volume":
                        g.DrawPolygon(p, new[] { new PointF(4, 9), new PointF(8, 9), new PointF(13, 5), new PointF(13, 19), new PointF(8, 15), new PointF(4, 15) });
                        g.DrawArc(p, 12, 8.5f, 7, 7, -55, 110);
                        break;
                }
            }
            g.Restore(state);
        }

        static PointF[] Hexagon(float cx, float cy, float r)
        {
            var points = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI / 3 * i - Math.PI / 2;
                points[i] = new PointF((float)(cx + Math.Cos(a) * r), (float)(cy + Math.Sin(a) * r));
            }
            return points;
        }

        DockItem Hit(Point p)
        {
            if (trash.Box.Contains(p)) return trash;
            foreach (var item in Row())
                if (item.Box.Contains(p)) return item;
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = Hit(e.Location);
            if (hit != hovered) { hovered = hit; dirty = true; }
            Cursor = hit != null || tray.Contains(e.Location) || clock.Contains(e.Location) ? DhCursors.Pointer : DhCursors.Auto;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = null;
            dirty = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var hit = Hit(e.Location);
            if (e.Button == MouseButtons.Left)
            {
                if (hit != null) Open(hit);
                else if (tray.Contains(e.Location)) DockItems.Press(0x5B, 0x41);
                else if (clock.Contains(e.Location)) DockItems.Press(0x5B, 0x4E);
            }
            else if (e.Button == MouseButtons.Middle && hit != null && hit.Kind == DockKind.App && !hit.IsIcarus) DockItems.Start(hit);
            else if (e.Button == MouseButtons.Right && (hit != null || bar.Contains(e.Location))) ShowMenu(hit);
            stale = true;
        }

        void Open(DockItem item)
        {
            switch (item.Kind)
            {
                case DockKind.Start: DockItems.Press(0x5B); break;
                case DockKind.Trash: DockItems.OpenTrash(); break;
                default:
                    if (item.IsIcarus) { if (IcarusClicked != null) IcarusClicked(); }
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