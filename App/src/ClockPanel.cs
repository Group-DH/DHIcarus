/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class Notice
    {
        public string Key, Title, Body;
        public Image Logo;
        public DateTime When;
        public Action Open;
    }

    static class Notices
    {
        static readonly HashSet<string> dismissed = new HashSet<string>();

        public static void Dismiss(string key)
        {
            dismissed.Add(key);
        }

        static Image Logo(string name)
        {
            var app = Apps.All.FirstOrDefault(a => a.Name == name);
            return app == null ? null : app.Logo;
        }

        public static string CalendarArg(DateTime day, long id)
        {
            return "--open-calendar=" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + (id > 0 ? ":" + id.ToString(CultureInfo.InvariantCulture) : "");
        }

        public static List<Notice> Collect(MailStatus mail, Action<string, string> openDh, Action openApps)
        {
            var list = new List<Notice>();
            var now = DateTime.Now;
            if (mail != null)
            {
                IEnumerable<AgendaItem> soon = mail.HasCalendar
                    ? mail.Agenda.Where(a => !a.AllDay && a.Start >= now.AddMinutes(-10) && a.Start <= now.AddMinutes(60))
                    : mail.Meetings.Select(m => new AgendaItem { Title = m.Title, Start = m.Start.ToLocalTime(), End = m.Start.ToLocalTime() }).Where(a => a.Start >= now.AddMinutes(-10) && a.Start <= now.AddMinutes(60));
                foreach (var meeting in soon.OrderBy(a => a.Start).Take(2))
                {
                    var m = meeting;
                    bool started = m.Start <= now;
                    list.Add(new Notice
                    {
                        Key = "meet:" + m.Id + ":" + m.Start.Ticks,
                        Logo = Logo("DHMail"),
                        Title = started ? Settings.T("Started at ", "Begonnen om ", "A commencé à ", "Begonnen um ") + m.Start.ToString("HH:mm") : Settings.T("Meeting at ", "Afspraak om ", "Rendez-vous à ", "Termin um ") + m.Start.ToString("HH:mm"),
                        Body = m.Title.Length > 0 ? m.Title : Settings.T("Event", "Afspraak", "Événement", "Termin"),
                        When = m.Start,
                        Open = () => openDh("DHMail", CalendarArg(m.Start, m.Id))
                    });
                }
                if (mail.Fresh)
                {
                    foreach (var recent in mail.Recent)
                    {
                        var r = recent;
                        list.Add(new Notice
                        {
                            Key = r.Key,
                            Logo = Logo("DHMail"),
                            Title = r.From.Length > 0 ? r.From : "DHMail",
                            Body = r.Subject.Length > 0 ? r.Subject : Settings.T("(no subject)", "(geen onderwerp)", "(sans objet)", "(kein Betreff)"),
                            When = r.Date,
                            Open = () => openDh("DHMail", "--open-mail=" + r.Account + ":" + r.Folder + ":" + r.Uid)
                        });
                    }
                    int extra = mail.Unread - mail.Recent.Count;
                    if (extra > 0)
                    {
                        string body = mail.Recent.Count == 0
                            ? Settings.T(extra + " unread emails", extra + " ongelezen e-mails", extra + " e-mails non lus", extra + " ungelesene E-Mails")
                            : Settings.T(extra + " more unread emails", "Nog " + extra + " ongelezen e-mails", extra + " autres e-mails non lus", extra + " weitere ungelesene E-Mails");
                        list.Add(new Notice { Key = "mail:unread:" + mail.Unread, Logo = Logo("DHMail"), Title = "DHMail", Body = body, When = mail.Updated.ToLocalTime(), Open = () => openDh("DHMail", null) });
                    }
                }
            }
            var terminal = GroupStatus.Terminal();
            if (terminal != null && (DateTime.UtcNow - terminal.At).TotalMinutes < 30)
            {
                string seconds = terminal.Seconds >= 60 ? (int)(terminal.Seconds / 60) + " min " + (int)(terminal.Seconds % 60) + " s" : Math.Round(terminal.Seconds) + " s";
                list.Add(new Notice
                {
                    Key = "term:" + terminal.Id,
                    Logo = Logo("DHTerminal"),
                    Title = "DHTerminal",
                    Body = terminal.Ok ? Settings.T("Command finished in ", "Opdracht klaar in ", "Commande terminée en ", "Befehl fertig in ") + seconds : Settings.T("Command failed after ", "Opdracht mislukt na ", "Commande échouée après ", "Befehl fehlgeschlagen nach ") + seconds,
                    When = terminal.At.ToLocalTime(),
                    Open = () => openDh("DHTerminal", null)
                });
            }
            foreach (var app in Apps.All)
            {
                if (!app.UpdateAvailable) continue;
                list.Add(new Notice
                {
                    Key = "upd:" + app.Name + ":" + app.Latest.Version,
                    Logo = app.Logo,
                    Title = app.Name,
                    Body = Settings.T("Update available: v", "Update beschikbaar: v", "Mise à jour disponible : v", "Update verfügbar: v") + app.Latest.Version,
                    When = app.CheckedAt == DateTime.MinValue ? now : app.CheckedAt.ToLocalTime(),
                    Open = openApps
                });
            }
            list.RemoveAll(n => dismissed.Contains(n.Key));
            return list;
        }
    }

    sealed class ClockPanel : Flyout
    {
        const int W = 360, Pad = 16, Card = 60, CardGap = 8, Cell = 36, AgendaRow = 34;

        readonly Action<string, string> openDh;
        readonly Action openApps;
        readonly CultureInfo culture = DhDatePicker.Culture;
        readonly Dictionary<DateTime, List<AgendaItem>> days = new Dictionary<DateTime, List<AgendaItem>>();
        readonly DhApp mailApp = Apps.All[1];
        MailStatus mail;
        List<Notice> notices;
        DateTime month, selected;
        int maxCards = 4, agendaRows = 5;

        public ClockPanel(Action<string, string> openDh, Action openApps) : base("clock")
        {
            this.openDh = openDh;
            this.openApps = openApps;
            AccessibleName = Settings.T("Notifications and calendar", "Meldingen en agenda", "Notifications et agenda", "Benachrichtigungen und Kalender");
            Apps.Detect(mailApp);
            selected = DateTime.Today;
            month = new DateTime(selected.Year, selected.Month, 1);
            mail = GroupStatus.Mail();
            if (mail != null)
                foreach (var item in mail.Agenda)
                {
                    var first = item.Start.Date;
                    var last = item.AllDay ? item.End.Date.AddDays(-1) : (item.End > item.Start ? item.End.AddTicks(-1).Date : first);
                    if ((last - first).TotalDays > 40) last = first.AddDays(40);
                    for (var d = first; d <= last; d = d.AddDays(1))
                    {
                        List<AgendaItem> list;
                        if (!days.TryGetValue(d, out list)) days[d] = list = new List<AgendaItem>();
                        list.Add(item);
                    }
                }
            foreach (var list in days.Values) list.Sort((a, b) => a.AllDay != b.AllDay ? (a.AllDay ? -1 : 1) : a.Start.CompareTo(b.Start));
            notices = Notices.Collect(mail, openDh, openApps);
        }

        int CardsHeight
        {
            get
            {
                int shown = Math.Min(maxCards, notices.Count);
                return shown == 0 ? 44 : shown * Card + (shown - 1) * CardGap + (notices.Count > shown ? 22 : 0);
            }
        }

        int Total
        {
            get { return Pad + 30 + 8 + CardsHeight + 6 + 26 + 12 + 1 + 14 + 32 + 6 + 22 + Cell * 6 + 10 + 1 + 12 + 26 + 6 + AgendaRow * agendaRows + Pad; }
        }

        protected override int Measure()
        {
            maxCards = 4;
            agendaRows = 5;
            while (S(Total) > MaxHeight && maxCards > 1) maxCards--;
            while (S(Total) > MaxHeight && agendaRows > 2) agendaRows--;
            ClientSize = new Size(S(W), S(Total));
            return ClientSize.Height;
        }

        string Capital(string s)
        {
            return s.Length == 0 ? s : char.ToUpper(s[0], culture) + s.Substring(1);
        }

        string Ago(DateTime when)
        {
            var span = DateTime.Now - when;
            if (when == DateTime.MinValue) return "";
            if (span.TotalSeconds < 0) return when.ToString("HH:mm");
            if (span.TotalMinutes < 1) return Settings.T("now", "nu", "maintenant", "jetzt");
            if (span.TotalMinutes < 60) return (int)span.TotalMinutes + " min";
            if (when.Date == DateTime.Today) return when.ToString("HH:mm");
            return when.ToString("d MMM", culture).Replace(".", "");
        }

        void Launch(Action action)
        {
            Close();
            if (action != null) action();
        }

        protected override void Draw(Graphics g)
        {
            int x = S(Pad), inner = ClientSize.Width - S(Pad) * 2, y = S(Pad);
            var header = new Rectangle(x, y, inner, S(30));
            Write(g, Settings.T("Notifications", "Meldingen", "Notifications", "Benachrichtigungen"), TitleFont, Theme.Text, header);
            if (notices.Count > 0)
                Link(g, Settings.T("Clear all", "Alles wissen", "Tout effacer", "Alle löschen"), header, "clear", () =>
                {
                    foreach (var n in notices) Notices.Dismiss(n.Key);
                    notices = new List<Notice>();
                    Relayout();
                }, true);
            y += S(30 + 8);

            if (notices.Count == 0)
            {
                var empty = new Rectangle(x, y, inner, S(44));
                Theme.FillRounded(g, CardColor, empty, S(10));
                Write(g, Settings.T("No new notifications", "Geen nieuwe meldingen", "Aucune nouvelle notification", "Keine neuen Benachrichtigungen"), SmallFont, Theme.Muted, empty, TextFormatFlags.HorizontalCenter);
            }
            else
            {
                int shown = Math.Min(maxCards, notices.Count);
                for (int i = 0; i < shown; i++)
                    DrawCard(g, notices[i], new Rectangle(x, y + S((Card + CardGap) * i), inner, S(Card)));
                if (notices.Count > shown)
                    Write(g, "+" + (notices.Count - shown) + " " + Settings.T("more", "meer", "de plus", "weitere"), TinyFont, Theme.Muted, new Rectangle(x, y + S((Card + CardGap) * shown - CardGap + 4), inner, S(18)), TextFormatFlags.HorizontalCenter);
            }
            y += S(CardsHeight + 6);
            Link(g, Settings.T("Windows notifications", "Windows-meldingen", "Notifications Windows", "Windows-Benachrichtigungen"), new Rectangle(x, y, inner, S(26)), "windows", () => Launch(() => DockItems.Press(0x5B, 0x4E)), true);
            y += S(26 + 12);
            Divider(g, y);
            y += 1 + S(14);

            DrawMonth(g, x, y, inner);
            y += S(32 + 6 + 22 + Cell * 6 + 10);
            Divider(g, y);
            y += 1 + S(12);
            DrawAgenda(g, x, y, inner);
        }

        void DrawCard(Graphics g, Notice n, Rectangle r)
        {
            string id = "n:" + n.Key, close = "x:" + n.Key;
            bool hover = IsHot(id) || IsHot(close);
            Theme.FillRounded(g, hover ? CardHover : CardColor, r, S(10));
            int logo = S(28);
            if (n.Logo != null) g.DrawImage(n.Logo, new Rectangle(r.X + S(12), r.Y + (r.Height - logo) / 2, logo, logo));
            int left = r.X + S(52), right = r.Right - S(12);
            string when = Ago(n.When);
            int whenWidth = when.Length > 0 ? TextWidth(g, when, TinyFont) + S(8) : 0;
            Write(g, n.Title, BoldFont, Theme.Text, new Rectangle(left, r.Y + S(10), right - left - Math.Max(whenWidth, hover ? S(28) : 0), S(20)));
            Write(g, n.Body, SmallFont, Theme.Muted, new Rectangle(left, r.Y + S(31), right - left, S(18)));
            AddZone(r, id, () => Launch(n.Open));
            if (hover)
            {
                var x = new Rectangle(r.Right - S(32), r.Y + S(6), S(26), S(26));
                if (IsHot(close)) Theme.FillRounded(g, Theme.Hover, x, S(6));
                int size = S(14);
                Glyphs.Draw(g, "close", new RectangleF(x.X + (x.Width - size) / 2f, x.Y + (x.Height - size) / 2f, size, size), Theme.Muted);
                AddZone(x, close, () =>
                {
                    Notices.Dismiss(n.Key);
                    notices.Remove(n);
                    Relayout();
                });
            }
            else if (when.Length > 0)
                Write(g, when, TinyFont, Theme.Muted, new Rectangle(right - whenWidth, r.Y + S(10), whenWidth, S(20)), TextFormatFlags.Right);
        }

        DateTime GridStart
        {
            get
            {
                int offset = ((int)month.DayOfWeek - (int)culture.DateTimeFormat.FirstDayOfWeek + 7) % 7;
                return month.AddDays(-offset);
            }
        }

        void DrawMonth(Graphics g, int x, int y, int inner)
        {
            var head = new Rectangle(x, y, inner, S(32));
            string title = Capital(culture.DateTimeFormat.GetMonthName(month.Month)) + " " + month.Year;
            Write(g, title, TitleFont, Theme.Text, new Rectangle(head.X + S(4), head.Y, inner - S(160), head.Height));
            IconButton(g, new Rectangle(head.Right - S(32), head.Y, S(32), S(32)), "next", "right", () => { month = month.AddMonths(1); Invalidate(); });
            IconButton(g, new Rectangle(head.Right - S(68), head.Y, S(32), S(32)), "prev", "left", () => { month = month.AddMonths(-1); Invalidate(); });
            bool away = month != new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1) || selected != DateTime.Today;
            if (away)
                Link(g, Settings.T("Today", "Vandaag", "Aujourd'hui", "Heute"), new Rectangle(head.X, head.Y, inner - S(72), head.Height), "today", () =>
                {
                    selected = DateTime.Today;
                    month = new DateTime(selected.Year, selected.Month, 1);
                    Invalidate();
                }, true);
            y += S(32 + 6);
            float cw = inner / 7f;
            var first = culture.DateTimeFormat.FirstDayOfWeek;
            for (int i = 0; i < 7; i++)
            {
                string name = culture.DateTimeFormat.GetShortestDayName((DayOfWeek)(((int)first + i) % 7));
                Write(g, Capital(name.TrimEnd('.')), TinyFont, Theme.Muted, new Rectangle((int)(x + cw * i), y, (int)cw, S(22)), TextFormatFlags.HorizontalCenter);
            }
            y += S(22);
            var start = GridStart;
            for (int i = 0; i < 42; i++)
            {
                var day = start.AddDays(i);
                var cell = new Rectangle((int)(x + cw * (i % 7)), y + S(Cell) * (i / 7), (int)cw, S(Cell));
                DrawDay(g, day, cell);
            }
        }

        void DrawDay(Graphics g, DateTime day, Rectangle cell)
        {
            string id = "d:" + day.ToString("yyyyMMdd");
            bool today = day == DateTime.Today, chosen = day == selected, inMonth = day.Month == month.Month;
            float d = S(30);
            var circle = new RectangleF(cell.X + (cell.Width - d) / 2f, cell.Y + S(1), d, d);
            if (today)
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, circle);
            else if (chosen)
                using (var b = new SolidBrush(Theme.Tint)) g.FillEllipse(b, circle);
            else if (IsHot(id))
                using (var b = new SolidBrush(Theme.Hover)) g.FillEllipse(b, circle);
            if (chosen && today)
                using (var p = new Pen(Theme.Surface, S(2))) g.DrawEllipse(p, RectangleF.Inflate(circle, -S(2), -S(2)));
            Color ink = today ? Color.White : chosen ? Theme.AccentInk : inMonth ? Theme.Text : Theme.Mix(Theme.Surface, Theme.Muted, 0.6);
            Write(g, day.Day.ToString(), today || chosen ? BoldFont : BodyFont, ink, Rectangle.Round(circle), TextFormatFlags.HorizontalCenter);
            List<AgendaItem> list;
            if (days.TryGetValue(day, out list))
            {
                var colors = list.Select(a => a.Color).Distinct().Take(3).ToList();
                float dot = S(4), gap = S(3), total = colors.Count * dot + (colors.Count - 1) * gap;
                float dx = cell.X + (cell.Width - total) / 2f, dy = circle.Bottom + S(1);
                foreach (var color in colors)
                {
                    using (var b = new SolidBrush(inMonth ? color : Color.FromArgb(120, color))) g.FillEllipse(b, dx, dy, dot, dot);
                    dx += dot + gap;
                }
            }
            AddZone(cell, id, () =>
            {
                selected = day;
                if (day.Month != month.Month || day.Year != month.Year) month = new DateTime(day.Year, day.Month, 1);
                Invalidate();
            });
        }

        string DayLabel(DateTime day)
        {
            if (day == DateTime.Today) return Settings.T("Today", "Vandaag", "Aujourd'hui", "Heute");
            if (day == DateTime.Today.AddDays(1)) return Settings.T("Tomorrow", "Morgen", "Demain", "Morgen");
            if (day == DateTime.Today.AddDays(-1)) return Settings.T("Yesterday", "Gisteren", "Hier", "Gestern");
            return Capital(day.ToString(Settings.Language == "de" ? "dddd, d. MMMM" : "dddd d MMMM", culture));
        }

        void DrawAgenda(Graphics g, int x, int y, int inner)
        {
            var head = new Rectangle(x, y, inner, S(26));
            Write(g, DayLabel(selected), BoldFont, Theme.Text, new Rectangle(head.X + S(4), head.Y, inner - S(150), head.Height));
            if (mailApp.IsInstalled)
                Link(g, Settings.T("Open in DHMail", "Openen in DHMail", "Ouvrir dans DHMail", "In DHMail öffnen"), head, "open-mail", () => Launch(() => openDh("DHMail", Notices.CalendarArg(selected, 0))), true);
            y += S(26 + 6);
            var area = new Rectangle(x, y, inner, S(AgendaRow * agendaRows));
            if (!mailApp.IsInstalled || mail == null || !mail.HasCalendar)
            {
                string text = !mailApp.IsInstalled
                    ? Settings.T("Install DHMail to see your agenda here", "Installeer DHMail om hier je agenda te zien", "Installez DHMail pour voir votre agenda ici", "Installiere DHMail, um hier deinen Kalender zu sehen")
                    : Settings.T("Open DHMail once to show your agenda here", "Open DHMail één keer om hier je agenda te zien", "Ouvrez DHMail une fois pour voir votre agenda ici", "Öffne DHMail einmal, um hier deinen Kalender zu sehen");
                var box = new Rectangle(area.X, area.Y, area.Width, S(44));
                Theme.FillRounded(g, IsHot("agenda-empty") ? CardHover : CardColor, box, S(10));
                Write(g, text, SmallFont, Theme.Muted, box, TextFormatFlags.HorizontalCenter);
                AddZone(box, "agenda-empty", () => Launch(() => { if (mailApp.IsInstalled) openDh("DHMail", null); else openApps(); }));
                return;
            }
            List<AgendaItem> list;
            if (!days.TryGetValue(selected, out list) || list.Count == 0)
            {
                Write(g, Settings.T("No events", "Geen afspraken", "Aucun événement", "Keine Termine"), SmallFont, Theme.Muted, new Rectangle(area.X + S(4), area.Y, area.Width, S(AgendaRow)));
                return;
            }
            bool overflow = list.Count > agendaRows;
            int rows = overflow ? agendaRows - 1 : list.Count;
            for (int i = 0; i < rows; i++)
                DrawEvent(g, list[i], new Rectangle(area.X, area.Y + S(AgendaRow) * i, area.Width, S(AgendaRow)));
            if (overflow)
            {
                var more = new Rectangle(area.X, area.Y + S(AgendaRow) * rows, area.Width, S(AgendaRow));
                if (IsHot("more")) Theme.FillRounded(g, Theme.Hover, more, S(6));
                Write(g, "+" + (list.Count - rows) + " " + Settings.T("more in DHMail", "meer in DHMail", "de plus dans DHMail", "weitere in DHMail"), SmallFont, Theme.AccentInk, new Rectangle(more.X + S(12), more.Y, more.Width - S(12), more.Height));
                AddZone(more, "more", () => Launch(() => openDh("DHMail", Notices.CalendarArg(selected, 0))));
            }
        }

        void DrawEvent(Graphics g, AgendaItem e, Rectangle r)
        {
            string id = "e:" + e.Id + ":" + e.Start.Ticks;
            if (IsHot(id)) Theme.FillRounded(g, Theme.Hover, r, S(6));
            Theme.FillRounded(g, e.Color, new RectangleF(r.X + S(4), r.Y + S(7), S(3), r.Height - S(14)), S(1.5));
            string time;
            if (e.AllDay) time = Settings.T("All day", "Hele dag", "Toute la journée", "Ganztägig");
            else if (e.Start.Date != selected) time = "… " + e.End.ToString("HH:mm");
            else time = e.Start.ToString("HH:mm") + " – " + (e.End.Date == e.Start.Date ? e.End.ToString("HH:mm") : "…");
            bool past = !e.AllDay && e.End < DateTime.Now;
            Write(g, time, SmallFont, Theme.Muted, new Rectangle(r.X + S(14), r.Y, S(96), r.Height));
            string title = e.Title.Length > 0 ? e.Title : Settings.T("Event (DHMail is locked)", "Afspraak (DHMail is vergrendeld)", "Événement (DHMail est verrouillé)", "Termin (DHMail ist gesperrt)");
            Write(g, title, BoldFont, past ? Theme.Muted : Theme.Text, new Rectangle(r.X + S(114), r.Y, r.Width - S(118), r.Height));
            AddZone(r, id, () => Launch(() => openDh("DHMail", Notices.CalendarArg(selected, e.Id))));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -7 : e.KeyCode == Keys.Down ? 7 : 0;
            if (e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown)
            {
                month = month.AddMonths(e.KeyCode == Keys.PageUp ? -1 : 1);
                Invalidate();
                return;
            }
            if (step == 0) return;
            selected = selected.AddDays(step);
            month = new DateTime(selected.Year, selected.Month, 1);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            month = month.AddMonths(e.Delta > 0 ? -1 : 1);
            Invalidate();
        }
    }
}