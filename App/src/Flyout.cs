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
using System.Windows.Forms;

namespace DHIcarus
{
    abstract class Flyout : Form
    {
        protected sealed class Zone
        {
            public Rectangle Rect;
            public string Id;
            public Action Click;
        }

        static Flyout current;
        static string closedKind;
        static DateTime closedAt;

        protected readonly List<Zone> zones = new List<Zone>();
        protected readonly Font TitleFont = Theme.SemiboldFont(15f), BoldFont = Theme.SemiboldFont(13f), BodyFont = Theme.UiFont(13f), SmallFont = Theme.UiFont(12f), TinyFont = Theme.UiFont(11f), TinyBold = Theme.SemiboldFont(11f);
        protected string hot;
        public readonly string Kind;

        protected Flyout(string kind)
        {
            Kind = kind;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            TopMost = true;
            BackColor = Theme.Surface;
            Cursor = DhCursors.Auto;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public static bool IsOpen(string kind)
        {
            return current != null && !current.IsDisposed && current.Kind == kind;
        }

        public static bool Toggle(string kind)
        {
            if (IsOpen(kind))
            {
                current.Close();
                return true;
            }
            if (closedKind == kind && (DateTime.UtcNow - closedAt).TotalMilliseconds < 350) return true;
            CloseAll();
            return false;
        }

        public static void CloseAll()
        {
            if (current != null && !current.IsDisposed) current.Close();
        }

        public static event Action StateChanged;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                cp.ExStyle |= 0x80;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
            Theme.RoundCorners(Handle, false);
        }

        public void Present()
        {
            current = this;
            LayeredForm.Paused = true;
            Measure();
            Pin();
            Show();
            Activate();
            Native.SetForegroundWindow(Handle);
            if (Native.GetForegroundWindow() != Handle)
            {
                Native.keybd_event(0x12, 0, 0, UIntPtr.Zero);
                Native.keybd_event(0x12, 0, 2, UIntPtr.Zero);
                Native.SetForegroundWindow(Handle);
            }
            if (StateChanged != null) StateChanged();
        }

        protected abstract int Measure();

        protected void Relayout()
        {
            int height = Measure();
            if (height != ClientSize.Height) Pin();
            Invalidate();
        }

        void Pin()
        {
            var work = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(work.Right - Width - S(12), Math.Max(work.Top + S(8), work.Bottom - Height - S(12)));
        }

        protected int MaxHeight
        {
            get { return Screen.PrimaryScreen.WorkingArea.Height - S(24); }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!IsDisposed) BeginInvoke(new Action(() => { if (!IsDisposed) Close(); }));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (current == this) current = null;
            closedKind = Kind;
            closedAt = DateTime.UtcNow;
            LayeredForm.Paused = false;
            foreach (var font in new[] { TitleFont, BoldFont, BodyFont, SmallFont, TinyFont, TinyBold }) font.Dispose();
            base.OnFormClosed(e);
            if (StateChanged != null) StateChanged();
        }

        protected static int S(double v) { return Theme.S(v); }

        protected void Later(Action action)
        {
            try
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(() => { if (!IsDisposed) action(); }));
            }
            catch { }
        }

        protected void AddZone(Rectangle rect, string id, Action click)
        {
            zones.Add(new Zone { Rect = rect, Id = id, Click = click });
        }

        protected Zone ZoneAt(Point p)
        {
            for (int i = zones.Count - 1; i >= 0; i--)
                if (zones[i].Rect.Contains(p)) return zones[i];
            return null;
        }

        protected bool IsHot(string id)
        {
            return hot == id;
        }

        protected static Color CardColor
        {
            get { return Theme.Dark ? Color.FromArgb(28, 34, 48) : Color.FromArgb(243, 245, 248); }
        }

        protected static Color CardHover
        {
            get { return Theme.Dark ? Color.FromArgb(36, 43, 60) : Color.FromArgb(232, 236, 242); }
        }

        protected static void Write(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            Write(g, text, font, color, r, TextFormatFlags.Left);
        }

        protected static void Write(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags extra)
        {
            TextRenderer.DrawText(g, text ?? "", font, r, color, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | extra);
        }

        protected static int TextWidth(Graphics g, string text, Font font)
        {
            return TextRenderer.MeasureText(g, text ?? "", font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        }

        protected void IconButton(Graphics g, Rectangle r, string id, string glyph, Action click)
        {
            if (IsHot(id)) Theme.FillRounded(g, Theme.Hover, r, S(6));
            int size = S(18);
            Glyphs.Draw(g, glyph, new RectangleF(r.X + (r.Width - size) / 2f, r.Y + (r.Height - size) / 2f, size, size), Theme.Text);
            AddZone(r, id, click);
        }

        protected void Link(Graphics g, string text, Rectangle r, string id, Action click, bool right)
        {
            int w = TextWidth(g, text, SmallFont) + S(12);
            var box = new Rectangle(right ? r.Right - w : r.X, r.Y + (r.Height - S(26)) / 2, w, S(26));
            if (IsHot(id)) Theme.FillRounded(g, Theme.Hover, box, S(6));
            Write(g, text, SmallFont, Theme.AccentInk, box, TextFormatFlags.HorizontalCenter);
            AddZone(box, id, click);
        }

        protected void Divider(Graphics g, int y)
        {
            using (var p = new Pen(Theme.LineSoft, 1)) g.DrawLine(p, 0, y, ClientSize.Width, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            zones.Clear();
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Draw(g);
            var p = PointToClient(Cursor.Position);
            var zone = ZoneAt(p);
            string id = zone == null ? null : zone.Id;
            if (id != hot && ClientRectangle.Contains(p))
            {
                hot = id;
                BeginInvoke(new Action(Invalidate));
            }
        }

        protected abstract void Draw(Graphics g);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var zone = ZoneAt(e.Location);
            string id = zone == null ? null : zone.Id;
            if (id != hot)
            {
                hot = id;
                Invalidate();
            }
            Cursor = zone != null && zone.Click != null ? DhCursors.Pointer : DhCursors.Auto;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot == null) return;
            hot = null;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            var zone = ZoneAt(e.Location);
            if (zone != null && zone.Click != null) zone.Click();
        }
    }
}