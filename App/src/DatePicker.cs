/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class DhDatePicker : Control
    {
        DateTime? value;
        bool hover;
        DhCalendar calendar;
        DateTime closedAt;

        public event Action ValueChanged;
        public string Placeholder = "Pick a date";

        public DhDatePicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Height = Theme.S(38);
            Font = Theme.UiFont(14);
            Cursor = DhCursors.Pointer;
            TabStop = true;
            AccessibleRole = AccessibleRole.ComboBox;
        }

        public DateTime? Value
        {
            get { return value; }
            set
            {
                this.value = value;
                AccessibleDescription = Label;
                Invalidate();
                if (ValueChanged != null) ValueChanged();
            }
        }

        public bool IsOpen { get { return calendar != null && !calendar.IsDisposed; } }

        string Label { get { return value.HasValue ? value.Value.ToString(Settings.Language == "de" ? "d. MMMM" : "d MMMM", Culture) : ""; } }

        public static CultureInfo Culture
        {
            get
            {
                try { return CultureInfo.GetCultureInfo(Settings.Language == "en" ? "en-GB" : Settings.Language); }
                catch { return CultureInfo.InvariantCulture; }
            }
        }

        public void Open()
        {
            if (IsOpen || (DateTime.Now - closedAt).TotalMilliseconds < 250) return;
            calendar = new DhCalendar(value ?? DateTime.Today, value);
            calendar.Picked += day => Value = day;
            calendar.FormClosed += (s, e) => { closedAt = DateTime.Now; calendar = null; Invalidate(); if (!IsDisposed && FindForm() != null && FindForm().ContainsFocus) Focus(); };
            var below = PointToScreen(new Point(0, Height + Theme.S(6)));
            var area = Screen.FromControl(this).WorkingArea;
            int top = below.Y + calendar.Height > area.Bottom ? PointToScreen(Point.Empty).Y - Theme.S(6) - calendar.Height : below.Y;
            calendar.Location = new Point(Math.Max(area.Left + Theme.S(8), Math.Min(below.X, area.Right - calendar.Width - Theme.S(8))), top);
            calendar.Show(FindForm());
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            Open();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || keyData == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || (e.KeyCode == Keys.Down && e.Alt) || e.KeyCode == Keys.F4)
            {
                e.Handled = e.SuppressKeyPress = true;
                Open();
            }
            else if ((e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) && value.HasValue) Value = null;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
            bool active = IsOpen || Focused;
            if (active) Theme.StrokeRounded(g, Theme.Tint, RectangleF.Inflate(r, Theme.S(1), Theme.S(1)), Theme.S(9), Theme.S(3));
            Theme.FillRounded(g, hover && !active ? Theme.Mix(Theme.Surface, Theme.Hover, 0.5) : Theme.Surface, r, Theme.S(8));
            Theme.StrokeRounded(g, active ? Theme.Accent : Theme.Line, r, Theme.S(8), Theme.S(active ? 1.5 : 1));
            int pad = Theme.S(12), icon = Theme.S(18);
            string text = Label;
            TextRenderer.DrawText(g, text.Length > 0 ? text : Placeholder, Font, new Rectangle(pad, 0, Width - pad * 2 - icon - Theme.S(6), Height), text.Length > 0 ? Theme.Text : Theme.Mix(Theme.Surface, Theme.Muted, 0.75), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            DhCalendar.DrawCalendarIcon(g, new RectangleF(Width - pad - icon, (Height - icon) / 2f, icon, icon), active ? Theme.Accent : Theme.Muted);
        }
    }

    sealed class DhCalendar : Form
    {
        enum View { Days, Months, Years }

        const int Pad = 12, Header = 32, Gap = 6, Week = 24, Cell = 34, Rows = 6, Foot = 38;
        View view = View.Days;
        DateTime month, focus;
        readonly DateTime? selected;
        string hot;
        public event Action<DateTime?> Picked;

        public DhCalendar(DateTime start, DateTime? selected)
        {
            this.selected = selected;
            month = new DateTime(start.Year, start.Month, 1);
            focus = start.Date;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            BackColor = Theme.Surface;
            Cursor = DhCursors.Auto;
            AccessibleName = "Choose a date";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            ClientSize = new Size(Theme.S(296), Theme.S(Pad + Header + Gap + Week + Cell * Rows + 4 + Foot + 8));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            BeginInvoke(new Action(Close));
        }

        static int S(double v) { return Theme.S(v); }

        Rectangle HeaderRect { get { return new Rectangle(S(Pad), S(Pad), ClientSize.Width - S(Pad) * 2, S(Header)); } }
        Rectangle PrevRect { get { return new Rectangle(S(Pad), S(Pad), S(32), S(32)); } }
        Rectangle NextRect { get { return new Rectangle(ClientSize.Width - S(Pad) - S(32), S(Pad), S(32), S(32)); } }
        int BodyTop { get { return S(Pad + Header + Gap); } }
        int BodyBottom { get { return BodyTop + S(Week + Cell * Rows); } }
        Rectangle FootRect { get { return new Rectangle(S(Pad), BodyBottom + S(4), ClientSize.Width - S(Pad) * 2, S(Foot)); } }

        string MonthName { get { var c = DhDatePicker.Culture; return Capital(c.DateTimeFormat.GetMonthName(month.Month), c); } }

        static string Capital(string s, CultureInfo c)
        {
            return s.Length == 0 ? s : char.ToUpper(s[0], c) + s.Substring(1);
        }

        void TitleRects(Graphics g, out Rectangle monthRect, out Rectangle yearRect)
        {
            using (var f = Theme.UiFont(14, FontStyle.Bold))
            {
                string yearText = view == View.Years ? YearRangeLabel : month.Year.ToString();
                int mw = view == View.Days ? TextRenderer.MeasureText(g, MonthName, f, Size.Empty, TextFormatFlags.NoPadding).Width + S(16) : 0;
                int yw = TextRenderer.MeasureText(g, yearText, f, Size.Empty, TextFormatFlags.NoPadding).Width + S(16);
                int total = mw + yw + (mw > 0 ? S(2) : 0), left = (ClientSize.Width - total) / 2, top = S(Pad) + (S(Header) - S(28)) / 2;
                monthRect = new Rectangle(left, top, mw, S(28));
                yearRect = new Rectangle(left + mw + (mw > 0 ? S(2) : 0), top, yw, S(28));
            }
        }

        int FirstYear { get { return month.Year - ((month.Year % 12) + 12) % 12; } }
        string YearRangeLabel { get { return FirstYear + " – " + (FirstYear + 11); } }

        DateTime GridStart
        {
            get
            {
                int shift = ((int)month.DayOfWeek + 6) % 7;
                return month.AddDays(-shift);
            }
        }

        Rectangle DayRect(int index)
        {
            int col = index % 7, row = index / 7;
            float w = (ClientSize.Width - S(Pad) * 2) / 7f;
            int cx = (int)(S(Pad) + w * col + w / 2), cy = BodyTop + S(Week) + S(Cell) * row + S(Cell) / 2;
            return new Rectangle(cx - S(16), cy - S(16), S(32), S(32));
        }

        Rectangle ChoiceRect(int index)
        {
            int col = index % 3, row = index / 3;
            float w = (ClientSize.Width - S(Pad) * 2) / 3f, h = (BodyBottom - BodyTop) / 4f;
            return Rectangle.Round(new RectangleF(S(Pad) + w * col + S(4), BodyTop + h * row + S(6), w - S(8), h - S(12)));
        }

        void FootRects(Graphics g, out Rectangle today, out Rectangle clear)
        {
            var foot = FootRect;
            using (var f = Theme.SemiboldFont(13))
            {
                int tw = TextRenderer.MeasureText(g, TodayText, f).Width + S(18), cw = TextRenderer.MeasureText(g, ClearText, f).Width + S(18);
                today = new Rectangle(foot.Left, foot.Top + (foot.Height - S(30)) / 2, tw, S(30));
                clear = selected.HasValue ? new Rectangle(foot.Right - cw, today.Top, cw, S(30)) : Rectangle.Empty;
            }
        }

        static string TodayText { get { return Settings.T("Today", "Vandaag", "Aujourd'hui", "Heute"); } }
        static string ClearText { get { return Settings.T("Clear", "Wissen", "Effacer", "Löschen"); } }

        string HitTest(Point p)
        {
            using (var g = CreateGraphics())
            {
                if (PrevRect.Contains(p)) return "prev";
                if (NextRect.Contains(p)) return "next";
                Rectangle m, y;
                TitleRects(g, out m, out y);
                if (view == View.Days && m.Contains(p)) return "month";
                if (y.Contains(p)) return "year";
                Rectangle today, clear;
                FootRects(g, out today, out clear);
                if (today.Contains(p)) return "today";
                if (clear.Contains(p)) return "clear";
            }
            if (view == View.Days)
            {
                var start = GridStart;
                for (int i = 0; i < 42; i++)
                    if (start.AddDays(i).Month == month.Month && DayRect(i).Contains(p)) return "d" + i;
            }
            else
                for (int i = 0; i < 12; i++)
                    if (ChoiceRect(i).Contains(p)) return "c" + i;
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string h = HitTest(e.Location);
            if (h == hot) return;
            hot = h;
            Cursor = h != null ? DhCursors.Pointer : DhCursors.Auto;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = null;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            string h = HitTest(e.Location);
            if (h == null) return;
            if (h == "prev") Step(-1);
            else if (h == "next") Step(1);
            else if (h == "month") view = View.Months;
            else if (h == "year") view = view == View.Years ? View.Days : View.Years;
            else if (h == "today") { Pick(DateTime.Today); return; }
            else if (h == "clear") { Pick(null); return; }
            else if (h[0] == 'd') { Pick(GridStart.AddDays(int.Parse(h.Substring(1)))); return; }
            else if (h[0] == 'c') Choose(int.Parse(h.Substring(1)));
            hot = HitTest(e.Location);
            Invalidate();
        }

        void Choose(int index)
        {
            if (view == View.Months)
            {
                month = new DateTime(month.Year, index + 1, 1);
                view = View.Days;
            }
            else
            {
                month = new DateTime(FirstYear + index, month.Month, 1);
                view = View.Months;
            }
            focus = new DateTime(month.Year, month.Month, Math.Min(focus.Day, DateTime.DaysInMonth(month.Year, month.Month)));
        }

        void Step(int sign)
        {
            if (view == View.Days) month = month.AddMonths(sign);
            else if (view == View.Months) month = month.AddYears(sign);
            else month = month.AddYears(12 * sign);
            focus = new DateTime(month.Year, month.Month, Math.Min(focus.Day, DateTime.DaysInMonth(month.Year, month.Month)));
            Invalidate();
        }

        void Pick(DateTime? day)
        {
            if (Picked != null) Picked(day);
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int move = 0;
            switch (keyData)
            {
                case Keys.Escape:
                    if (view != View.Days) { view = View.Days; Invalidate(); }
                    else Close();
                    return true;
                case Keys.Left: move = -1; break;
                case Keys.Right: move = 1; break;
                case Keys.Up: move = -7; break;
                case Keys.Down: move = 7; break;
                case Keys.PageUp: Step(-1); return true;
                case Keys.PageDown: Step(1); return true;
                case Keys.Home: Pick(DateTime.Today); return true;
                case Keys.Enter:
                case Keys.Space:
                    if (view == View.Days) Pick(focus);
                    else { Choose(view == View.Months ? focus.Month - 1 : Math.Max(0, Math.Min(11, focus.Year - FirstYear))); Invalidate(); }
                    return true;
            }
            if (move != 0 && view == View.Days)
            {
                focus = focus.AddDays(move);
                month = new DateTime(focus.Year, focus.Month, 1);
                Invalidate();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.StrokeRounded(g, Theme.Line, new RectangleF(0.5f, 0.5f, ClientSize.Width - 1, ClientSize.Height - 1), S(8), 1);

            DrawRound(g, PrevRect, hot == "prev" ? Theme.Tint : Color.Empty);
            DrawRound(g, NextRect, hot == "next" ? Theme.Tint : Color.Empty);
            DrawChevron(g, PrevRect, -1);
            DrawChevron(g, NextRect, 1);

            Rectangle mr, yr;
            TitleRects(g, out mr, out yr);
            using (var f = Theme.UiFont(14, FontStyle.Bold))
            {
                if (view == View.Days) TitleButton(g, mr, MonthName, f, hot == "month");
                TitleButton(g, yr, view == View.Years ? YearRangeLabel : month.Year.ToString(), f, hot == "year" || view == View.Years);
            }

            var culture = DhDatePicker.Culture;
            if (view == View.Days)
            {
                float w = (ClientSize.Width - S(Pad) * 2) / 7f;
                using (var f = Theme.UiFont(11, FontStyle.Bold))
                    for (int i = 0; i < 7; i++)
                    {
                        var dow = (DayOfWeek)((i + 1) % 7);
                        string name = Capital(culture.DateTimeFormat.GetAbbreviatedDayName(dow), culture);
                        if (name.Length > 2) name = name.Substring(0, 2);
                        TextRenderer.DrawText(g, name, f, new Rectangle((int)(S(Pad) + w * i), BodyTop, (int)w, S(Week)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                var start = GridStart;
                using (var f = Theme.SemiboldFont(13))
                    for (int i = 0; i < 42; i++)
                    {
                        var day = start.AddDays(i);
                        if (day.Month != month.Month) continue;
                        var r = DayRect(i);
                        bool isSelected = selected.HasValue && selected.Value.Date == day;
                        bool isToday = day == DateTime.Today;
                        if (isSelected) FillCircle(g, r, Theme.Accent);
                        else if (hot == "d" + i) FillCircle(g, r, Theme.Tint);
                        if (isToday || isSelected) using (var p = new Pen(Theme.Accent, S(2))) g.DrawEllipse(p, r.X + S(1), r.Y + S(1), r.Width - S(2), r.Height - S(2));
                        if (day == focus && Focused && !isSelected) using (var p = new Pen(Theme.Mix(Theme.Surface, Theme.Accent, 0.55), S(1.5)) { DashStyle = DashStyle.Dot }) g.DrawEllipse(p, r.X - S(2), r.Y - S(2), r.Width + S(4), r.Height + S(4));
                        TextRenderer.DrawText(g, day.Day.ToString(), f, r, isSelected ? Color.White : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
            }
            else
            {
                using (var f = Theme.SemiboldFont(13))
                    for (int i = 0; i < 12; i++)
                    {
                        var r = ChoiceRect(i);
                        string label = view == View.Months ? Capital(culture.DateTimeFormat.GetAbbreviatedMonthName(i + 1).TrimEnd('.'), culture) : (FirstYear + i).ToString();
                        bool isCurrent = view == View.Months ? i + 1 == DateTime.Today.Month && month.Year == DateTime.Today.Year : FirstYear + i == DateTime.Today.Year;
                        bool isSelected = view == View.Months ? i + 1 == month.Month : FirstYear + i == month.Year;
                        var rf = new RectangleF(r.X, r.Y, r.Width, r.Height);
                        if (isSelected) Theme.FillRounded(g, Theme.Accent, rf, S(10));
                        else if (hot == "c" + i) Theme.FillRounded(g, Theme.Tint, rf, S(10));
                        if (isCurrent && !isSelected) Theme.StrokeRounded(g, Theme.Accent, RectangleF.Inflate(rf, -S(1), -S(1)), S(9), S(1.5));
                        TextRenderer.DrawText(g, label, f, r, isSelected ? Color.White : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
            }

            using (var p = new Pen(Theme.LineSoft)) g.DrawLine(p, S(Pad), FootRect.Top, ClientSize.Width - S(Pad), FootRect.Top);
            Rectangle today, clear;
            FootRects(g, out today, out clear);
            using (var f = Theme.SemiboldFont(13))
            {
                if (hot == "today") Theme.FillRounded(g, Theme.Tint, today, S(8));
                TextRenderer.DrawText(g, TodayText, f, today, Theme.AccentInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                if (clear != Rectangle.Empty)
                {
                    if (hot == "clear") Theme.FillRounded(g, Theme.Hover, clear, S(8));
                    TextRenderer.DrawText(g, ClearText, f, clear, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
        }

        static void TitleButton(Graphics g, Rectangle r, string text, Font f, bool active)
        {
            if (active) Theme.FillRounded(g, Theme.Tint, r, S(8));
            TextRenderer.DrawText(g, text, f, r, active ? Theme.AccentInk : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        static void DrawRound(Graphics g, Rectangle r, Color color)
        {
            if (color != Color.Empty) FillCircle(g, r, color);
        }

        static void FillCircle(Graphics g, Rectangle r, Color color)
        {
            using (var b = new SolidBrush(color)) g.FillEllipse(b, r);
        }

        static void DrawChevron(Graphics g, Rectangle r, int dir)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, k = S(3.5);
            dir = -dir;
            using (var p = new Pen(Theme.Text, S(2.2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(cx + k * 0.7f * dir, cy - k * 1.6f), new PointF(cx - k * 0.9f * dir, cy), new PointF(cx + k * 0.7f * dir, cy + k * 1.6f) });
        }

        public static void DrawCalendarIcon(Graphics g, RectangleF box, Color color)
        {
            var state = g.Save();
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (var p = new Pen(color, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                using (var path = Theme.Rounded(new RectangleF(3.5f, 5, 17, 15.5f), 3)) g.DrawPath(p, path);
                g.DrawLine(p, 3.5f, 10, 20.5f, 10);
                g.DrawLine(p, 8, 3, 8, 7);
                g.DrawLine(p, 16, 3, 16, 7);
            }
            g.Restore(state);
        }
    }
}