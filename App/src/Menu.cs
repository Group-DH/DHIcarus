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
    // How a menu item looks: its icon, and whether it is a switch, a choice or a danger action.
    sealed class MenuLook
    {
        public string Icon;
        public bool Switch, Choice, Danger, Header;
        public string Note;
    }

    // The right-click menu in the style of the menus in the DH apps: dark, rounded, line icons and switches.
    sealed class DhMenu : ContextMenuStrip
    {
        readonly DhRenderer renderer = new DhRenderer();

        public DhMenu()
        {
            Renderer = renderer;
            ShowImageMargin = false;
            ShowCheckMargin = false;
            Padding = new Padding(Theme.S(5));
            BackColor = Theme.Page;
            ForeColor = Theme.Text;
            Font = Theme.UiFont(14);
            MinimumSize = new Size(Theme.S(266), 0);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Style(Handle);
        }

        // Takes on the current theme; the menu is rebuilt each time it opens.
        public void Restyle()
        {
            BackColor = Theme.Page;
            ForeColor = Theme.Text;
            if (IsHandleCreated) Style(Handle);
        }

        public static void Style(IntPtr handle)
        {
            Theme.RoundCorners(handle, false);
            try
            {
                var c = Theme.Line;
                int color = c.R | (c.G << 8) | (c.B << 16);
                Native.DwmSetWindowAttribute(handle, 34, ref color, 4);
            }
            catch { }
        }

        public void AddHeader(string title, string note)
        {
            var item = Make(title, new MenuLook { Icon = "hex", Header = true, Note = note }, null);
            item.Enabled = false;
            item.Height = Theme.S(40);
            Items.Add(item);
            Items.Add(new ToolStripSeparator { AutoSize = false, Height = Theme.S(9) });
        }

        public ToolStripMenuItem Add(string text, string icon, Action click)
        {
            var item = Make(text, new MenuLook { Icon = icon }, click);
            Items.Add(item);
            return item;
        }

        public ToolStripMenuItem AddDanger(string text, string icon, Action click)
        {
            var item = Make(text, new MenuLook { Icon = icon, Danger = true }, click);
            Items.Add(item);
            return item;
        }

        public ToolStripMenuItem AddSwitch(string text, string icon, bool on, Action click)
        {
            var item = Make(text, new MenuLook { Icon = icon, Switch = true }, click);
            item.Checked = on;
            Items.Add(item);
            return item;
        }

        public ToolStripMenuItem AddSub(string text, string icon)
        {
            var item = Make(text, new MenuLook { Icon = icon }, null);
            var drop = (ToolStripDropDownMenu)item.DropDown;
            drop.Renderer = renderer;
            drop.ShowImageMargin = false;
            drop.ShowCheckMargin = false;
            drop.Padding = new Padding(Theme.S(5));
            drop.BackColor = Theme.Page;
            drop.Font = Font;
            drop.MinimumSize = new Size(Theme.S(180), 0);
            drop.HandleCreated += (s, e) => Style(drop.Handle);
            drop.Opening += (s, e) => { drop.BackColor = Theme.Page; if (drop.IsHandleCreated) Style(drop.Handle); };
            Items.Add(item);
            return item;
        }

        public static ToolStripMenuItem Choice(string text, bool active, Action click)
        {
            var item = Make(text, new MenuLook { Choice = true }, click);
            item.Checked = active;
            item.Width = Theme.S(170);
            return item;
        }

        public void AddSeparator()
        {
            Items.Add(new ToolStripSeparator { AutoSize = false, Height = Theme.S(9) });
        }

        static ToolStripMenuItem Make(string text, MenuLook look, Action click)
        {
            var item = new ToolStripMenuItem(text) { Tag = look, AutoSize = false, Width = Theme.S(256), Height = Theme.S(34) };
            if (click != null) item.Click += (s, e) => click();
            return item;
        }

        sealed class DhRenderer : ToolStripRenderer
        {
            Font header, bold;

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (var b = new SolidBrush(Theme.Page)) e.Graphics.FillRectangle(b, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                int y = e.Item.Height / 2;
                using (var p = new Pen(Theme.LineSoft, Math.Max(1, Theme.S(1))))
                    e.Graphics.DrawLine(p, Theme.S(6), y, e.Item.Width - Theme.S(6), y);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                float size = Theme.S(14);
                var box = new RectangleF(e.ArrowRectangle.X + (e.ArrowRectangle.Width - size) / 2, e.ArrowRectangle.Y + (e.ArrowRectangle.Height - size) / 2, size, size);
                Icons.Draw(e.Graphics, "arrow", box, Theme.Muted);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var item = (ToolStripMenuItem)e.Item;
                var look = item.Tag as MenuLook ?? new MenuLook();
                var r = new RectangleF(0, 0, item.Width, item.Height);
                bool hot = item.Selected && item.Enabled || item.DropDown.Visible && item.HasDropDownItems;
                if (look.Choice && item.Checked) Theme.FillRounded(g, Theme.Tint, r, Theme.S(8));
                else if (hot) Theme.FillRounded(g, Theme.Hover, r, Theme.S(8));

                float icon = Theme.S(look.Header ? 22 : 18);
                var iconBox = new RectangleF(Theme.S(10), (r.Height - icon) / 2, icon, icon);
                if (look.Header) Icons.Draw(g, "hex", iconBox, Theme.Brand);
                else if (look.Choice) { if (item.Checked) Icons.Draw(g, "check", iconBox, Theme.AccentInk); }
                else if (look.Icon != null) Icons.Draw(g, look.Icon, iconBox, look.Danger ? Theme.Danger : Theme.Muted);

                if (look.Switch)
                {
                    float sw = Theme.S(34), sh = Theme.S(19);
                    var track = new RectangleF(r.Right - sw - Theme.S(10), (r.Height - sh) / 2, sw, sh);
                    if (item.Checked) Theme.FillRounded(g, Theme.Accent, track, sh / 2);
                    else
                    {
                        Theme.FillRounded(g, Theme.Page, track, sh / 2);
                        Theme.StrokeRounded(g, hot ? Theme.Accent : Theme.Mix(Theme.Page, Theme.Muted, 0.7), track, sh / 2, Theme.S(1.5));
                    }
                    float knob = Theme.S(11);
                    float kx = item.Checked ? track.Right - knob - Theme.S(4) : track.X + Theme.S(4);
                    using (var b = new SolidBrush(item.Checked ? Color.White : Theme.Muted))
                        g.FillEllipse(b, kx, track.Y + (sh - knob) / 2, knob, knob);
                }
                if (look.Header && look.Note != null)
                {
                    using (var f = Theme.UiFont(12))
                    {
                        var size = g.MeasureString(look.Note, f);
                        var pill = new RectangleF(r.Right - size.Width - Theme.S(18), (r.Height - size.Height - Theme.S(4)) / 2, size.Width + Theme.S(8), size.Height + Theme.S(4));
                        Theme.FillRounded(g, Theme.Tint, pill, Theme.S(6));
                        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                        using (var b = new SolidBrush(Theme.AccentInk)) g.DrawString(look.Note, f, b, pill.X + Theme.S(4), pill.Y + Theme.S(2));
                    }
                }
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var item = e.Item as ToolStripMenuItem;
                var look = item == null ? null : item.Tag as MenuLook;
                if (look == null) { base.OnRenderItemText(e); return; }
                int left = look.Header ? Theme.S(42) : Theme.S(40);
                e.TextRectangle = new Rectangle(left, 0, e.Item.Width - left - Theme.S(52), e.Item.Height);
                e.TextFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                if (look.Header)
                {
                    e.TextColor = Theme.Title;
                    if (header == null) header = new Font(e.TextFont.FontFamily, e.TextFont.Size * 1.08f, FontStyle.Bold, GraphicsUnit.Pixel);
                    e.TextFont = header;
                }
                else if (look.Choice && item.Checked)
                {
                    e.TextColor = Theme.AccentInk;
                    if (bold == null) bold = new Font(e.TextFont, FontStyle.Bold);
                    e.TextFont = bold;
                }
                else e.TextColor = !item.Enabled ? Theme.Muted : look.Danger ? Theme.Danger : Theme.Text;
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor, e.TextFormat);
            }
        }
    }
}