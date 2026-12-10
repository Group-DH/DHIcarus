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
    // A button like .btn and .btn--primary in the DH apps.
    sealed class DhButton : Control
    {
        bool hover, down, primary;

        public DhButton(string text, bool primary)
        {
            Text = text;
            this.primary = primary;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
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
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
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

    // A switch like .switch in the DH settings, with its label next to it.
    sealed class DhSwitch : Control
    {
        bool on, hover;
        public event EventHandler Changed;

        public DhSwitch(string label, bool on)
        {
            Text = label;
            this.on = on;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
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

    // A text box like .input in the DH apps: rounded, dark, with an accent border when focused.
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
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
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

    // The base of the DH dialogs: dark page, accent bar on top, no system chrome besides the title bar.
    class DhDialog : Form
    {
        public DhDialog()
        {
            BackColor = Theme.Page;
            ForeColor = Theme.Text;
            Font = Theme.UiFont(14);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var b = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b, 0, 0, ClientSize.Width, Theme.S(3));
        }

        protected static Label MakeLabel(string text, Font font, Color color)
        {
            return new Label { Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent, AutoSize = false, UseMnemonic = false };
        }
    }
}