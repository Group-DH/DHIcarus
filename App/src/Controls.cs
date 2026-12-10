/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class DhButton : Control
    {
        bool hover, down, primary;

        public DhButton(string text, bool primary)
        {
            Text = text;
            this.primary = primary;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = DhCursors.Pointer;
            Font = Theme.SemiboldFont(13.5f);
            Size = new Size(Theme.S(110), Theme.S(34));
            AccessibleRole = AccessibleRole.PushButton;
            TabStop = true;
        }

        public bool Primary
        {
            get { return primary; }
            set { if (primary != value) { primary = value; Invalidate(); } }
        }

        public int PreferredWidth()
        {
            return TextRenderer.MeasureText(Text, Font).Width + Theme.S(30);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Text; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? DhCursors.Pointer : DhCursors.Auto; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { down = true; Focus(); Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float inset = Theme.S(1);
            var r = new RectangleF(inset, inset, Width - inset * 2 - 1, Height - inset * 2 - 1);
            float radius = Theme.S(8);
            Color bg = primary ? (hover && Enabled ? Theme.AccentHover : Theme.Accent) : (down ? Theme.Mix(Theme.Page, Color.Gray, 0.07) : hover && Enabled ? Theme.Hover : Parent != null ? Parent.BackColor : Theme.Page);
            Color border = primary ? Theme.Accent : Theme.Line;
            Color fg = primary ? Color.White : Theme.Text;
            if (!Enabled)
            {
                Color under = Parent != null ? Parent.BackColor : Theme.Page;
                bg = Theme.Mix(under, bg, 0.55);
                border = Theme.Mix(under, border, 0.55);
                fg = Theme.Mix(under, fg, 0.55);
            }
            Theme.FillRounded(g, bg, r, radius);
            Theme.StrokeRounded(g, border, r, radius, Theme.S(1));
            if (Focused && ShowFocusCues)
                Theme.StrokeRounded(g, Theme.Brand, RectangleF.Inflate(r, -Theme.S(2), -Theme.S(2)), radius - 2, Theme.S(2));
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    sealed class DhSwitch : Control
    {
        bool on, hover;
        public event EventHandler Changed;

        public DhSwitch(string label, bool on)
        {
            Text = label;
            this.on = on;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = DhCursors.Pointer;
            Font = Theme.UiFont(14);
            Height = Theme.S(34);
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = label;
            TabStop = true;
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                AccessibleDescription = on ? "Aan" : "Uit";
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); On = !On; }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space) On = !On;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float sw = Theme.S(40), sh = Theme.S(22);
            var track = new RectangleF(Width - sw - Theme.S(3), (Height - sh) / 2, sw, sh);
            if (hover) Theme.FillRounded(g, Theme.Mix(Parent != null ? Parent.BackColor : Theme.Page, Theme.Accent, 0.16), RectangleF.Inflate(track, Theme.S(3), Theme.S(3)), sh / 2 + Theme.S(3));
            if (on) Theme.FillRounded(g, Theme.Accent, track, sh / 2);
            else
            {
                Theme.FillRounded(g, Theme.Page, track, sh / 2);
                Theme.StrokeRounded(g, hover ? Theme.Accent : Theme.Mix(Theme.Page, Theme.Muted, 0.7), track, sh / 2, Theme.S(1.5));
            }
            float knob = Theme.S(13);
            float kx = on ? track.Right - knob - Theme.S(4.5) : track.X + Theme.S(4.5);
            using (var b = new SolidBrush(on ? Color.White : Theme.Muted)) g.FillEllipse(b, kx, track.Y + (sh - knob) / 2, knob, knob);
            if (Focused && ShowFocusCues) Theme.StrokeRounded(g, Theme.Brand, RectangleF.Inflate(track, Theme.S(2), Theme.S(2)), sh / 2 + Theme.S(2), Theme.S(2));
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, (int)track.X - Theme.S(10), Height), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    sealed class DhInput : Control
    {
        public readonly TextBox Box = new TextBox();

        public DhInput()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = Theme.S(38);
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Surface;
            Box.ForeColor = Theme.Text;
            Box.Font = Theme.UiFont(14);
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Box.Cursor = DhCursors.Text;
            Controls.Add(Box);
            Cursor = DhCursors.Text;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = Theme.S(12);
            Box.SetBounds(pad, (Height - Box.PreferredHeight) / 2, Width - pad * 2, Box.PreferredHeight);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Box.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
            Theme.FillRounded(g, Theme.Surface, r, Theme.S(8));
            Theme.StrokeRounded(g, Box.Focused ? Theme.Accent : Theme.Line, r, Theme.S(8), Theme.S(Box.Focused ? 1.5 : 1));
        }
    }

    sealed class WindowDot : Control
    {
        public static readonly Color CloseColor = Color.FromArgb(255, 95, 87);
        public static readonly Color MinimizeColor = Color.FromArgb(255, 159, 10);
        readonly bool close;
        public bool Hot;

        public WindowDot(bool close)
        {
            this.close = close;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            Size = new Size(Theme.S(24), Theme.S(24));
            Cursor = DhCursors.Pointer;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = close ? Settings.T("Close", "Sluiten") : Settings.T("Minimize", "Minimaliseren");
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float d = Theme.S(13);
            var dot = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);
            using (var b = new SolidBrush(close ? CloseColor : MinimizeColor)) g.FillEllipse(b, dot);
            using (var p = new Pen(Color.FromArgb(40, 0, 0, 0), Math.Max(1, Theme.Dpi * 0.6f))) g.DrawEllipse(p, dot);
            if (!Hot) return;
            float cx = Width / 2f, cy = Height / 2f, k = Theme.S(3);
            using (var p = new Pen(Color.FromArgb(150, 0, 0, 0), Theme.S(1.4)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (close)
                {
                    g.DrawLine(p, cx - k, cy - k, cx + k, cy + k);
                    g.DrawLine(p, cx + k, cy - k, cx - k, cy + k);
                }
                else g.DrawLine(p, cx - k - 0.5f, cy, cx + k + 0.5f, cy);
            }
        }
    }

    class DhDialog : Form
    {
        public static readonly int TitleHeight = Theme.S(38);
        readonly WindowDot minimize = new WindowDot(false);
        readonly WindowDot close = new WindowDot(true);
        Image icon;

        public DhDialog()
        {
            BackColor = Theme.Page;
            ForeColor = Theme.Text;
            Font = Theme.UiFont(14);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = true;
            AutoScaleMode = AutoScaleMode.None;
            Cursor = DhCursors.Auto;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("apps.DHIcarus.png")) icon = Image.FromStream(stream);
            }
            catch { }
            minimize.Click += (s, e) => WindowState = FormWindowState.Minimized;
            close.Click += (s, e) => Close();
            foreach (var dot in new[] { minimize, close })
            {
                dot.MouseEnter += (s, e) => HotDots(true);
                dot.MouseLeave += (s, e) => HotDots(false);
            }
        }

        protected void AddTitleBar()
        {
            foreach (Control c in Controls) c.Top += TitleHeight;
            ClientSize = new Size(ClientSize.Width, ClientSize.Height + TitleHeight);
            int y = (TitleHeight - close.Height) / 2 + Theme.S(2);
            close.Location = new Point(ClientSize.Width - Theme.S(10) - close.Width, y);
            minimize.Location = new Point(close.Left - Theme.S(2) - minimize.Width, y);
            Controls.Add(minimize);
            Controls.Add(close);
        }

        void HotDots(bool hot)
        {
            minimize.Hot = close.Hot = hot;
            minimize.Invalidate();
            close.Invalidate();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x20000 | 0x80000;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
            DhMenu.Style(Handle);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate(new Rectangle(0, 0, ClientSize.Width, TitleHeight));
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84 && (int)m.Result == 1)
            {
                var p = PointToClient(new Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF)));
                if (p.Y < TitleHeight) m.Result = (IntPtr)2;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, 0, ClientSize.Width, Theme.S(3));
            int size = Theme.S(16), left = Theme.S(14), top = (TitleHeight - size) / 2 + Theme.S(2);
            if (icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, left, top, size, size);
            }
            using (var f = Theme.UiFont(12.5f))
                TextRenderer.DrawText(g, Text, f, new Rectangle(left + size + Theme.S(8), Theme.S(3), ClientSize.Width - Theme.S(140), TitleHeight - Theme.S(3)), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (var p = new Pen(Theme.LineSoft)) g.DrawLine(p, 0, TitleHeight, ClientSize.Width, TitleHeight);
        }

        protected static Label MakeLabel(string text, Font font, Color color)
        {
            return new Label { Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent, AutoSize = false, UseMnemonic = false };
        }

        protected static Label MakeLink(string text, Action click)
        {
            var link = new Label { Text = text, Font = Theme.UiFont(13), ForeColor = Theme.AccentInk, BackColor = Color.Transparent, AutoSize = true, Cursor = DhCursors.Pointer, UseMnemonic = false, AccessibleRole = AccessibleRole.Link };
            link.MouseEnter += (s, e) => link.Font = new Font(link.Font, FontStyle.Underline);
            link.MouseLeave += (s, e) => link.Font = new Font(link.Font, FontStyle.Regular);
            link.Click += (s, e) => click();
            return link;
        }
    }
}