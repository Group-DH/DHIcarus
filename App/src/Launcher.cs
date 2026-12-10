/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DHIcarus
{
    // The window that opens on a double-click on Icarus: every Group DH app, to open, install or update.
    sealed class Launcher : DhDialog
    {
        readonly Row[] rows;
        readonly Action<string> say;
        readonly Action<string> selfUpdate;

        public Launcher(Action<string> say, Action<string> selfUpdate)
        {
            this.say = say;
            this.selfUpdate = selfUpdate;
            Text = "Group DH apps";
            int pad = Theme.S(22), width = Theme.S(640);
            ClientSize = new Size(width, Theme.S(100));
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;

            var title = MakeLabel("Group DH apps", Theme.UiFont(19, FontStyle.Bold), Theme.Title);
            title.SetBounds(pad, Theme.S(22), width - pad * 2, Theme.S(28));
            var sub = MakeLabel(Settings.T("Open your apps, install what you are missing and keep everything up to date.", "Open je apps, installeer wat je nog mist en werk alles bij."), Theme.UiFont(13.5f), Theme.Muted);
            sub.SetBounds(pad, Theme.S(52), width - pad * 2, Theme.S(22));
            Controls.Add(title);
            Controls.Add(sub);

            rows = new Row[Apps.All.Length];
            int y = Theme.S(88);
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = new Row(this, Apps.All[i]);
                rows[i].SetBounds(pad, y, width - pad * 2, Theme.S(80));
                Controls.Add(rows[i]);
                y += Theme.S(80) + Theme.S(10);
            }

            var site = new LinkLabel { Text = "group-dh.com", Font = Theme.UiFont(13), LinkColor = Theme.AccentInk, ActiveLinkColor = Theme.Title, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Color.Transparent, AutoSize = true };
            site.Location = new Point(pad, y + Theme.S(6));
            site.LinkClicked += (s, e) => Open("https://group-dh.com");
            Controls.Add(site);
            var check = new DhButton(Settings.T("Check all", "Alles controleren"), false);
            check.Width = check.PreferredWidth();
            check.Location = new Point(width - pad - check.Width, y);
            check.Click += (s, e) => CheckAll(true);
            Controls.Add(check);
            ClientSize = new Size(width, y + check.Height + pad);
        }

        public void PlaceNear(Point point)
        {
            var area = Screen.FromPoint(point).WorkingArea;
            int x = Math.Max(area.Left + 8, Math.Min(area.Right - Width - 8, point.X - Width / 2));
            int y = Math.Max(area.Top + 8, Math.Min(area.Bottom - Height - 8, point.Y - Height - Theme.S(24)));
            Location = new Point(x, y);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CheckAll(false);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            foreach (var row in rows) if (!row.Busy) { Apps.Detect(row.App); row.UpdateState(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        void CheckAll(bool fresh)
        {
            foreach (var row in rows) row.Check(fresh);
        }

        internal void Say(string text)
        {
            if (say != null) say(text);
        }

        internal void SelfUpdate(string file)
        {
            if (selfUpdate != null) selfUpdate(file);
        }

        static void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
        }

        sealed class Row : Control
        {
            public readonly DhApp App;
            readonly Launcher owner;
            readonly DhButton main = new DhButton(Settings.T("Open", "Openen"), true);
            readonly DhButton second = new DhButton(Settings.T("Update", "Bijwerken"), false);
            string activity, note;
            Color noteColor = Theme.Muted;
            int progress = -1;
            bool busy, checking;

            public Row(Launcher owner, DhApp app)
            {
                this.owner = owner;
                App = app;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Surface;
                AccessibleRole = AccessibleRole.Grouping;
                AccessibleName = app.Name;
                main.Click += (s, e) => OnMain();
                second.Click += (s, e) => Upgrade();
                Controls.Add(main);
                Controls.Add(second);
                Apps.Detect(app);
                UpdateState();
            }

            public bool Busy { get { return busy; } }

            public async void Check(bool fresh)
            {
                if (busy) return;
                checking = true;
                note = null;
                UpdateState();
                await Apps.LatestAsync(App, fresh);
                checking = false;
                if (!IsDisposed) UpdateState();
            }

            void OnMain()
            {
                if (App.IsInstalled && !App.Self)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(App.Exe) { UseShellExecute = true });
                        owner.Say(Settings.T("Opening ", "") + App.Name + Settings.T("!", " gaat open!"));
                    }
                    catch (Exception e) { Note(Settings.T("Could not open: ", "Openen lukte niet: ") + e.Message, Theme.Danger); }
                    return;
                }
                Upgrade();
            }

            async void Upgrade()
            {
                if (busy) return;
                busy = true;
                note = null;
                activity = Settings.T("Checking GitHub…", "Controleren op GitHub…");
                UpdateState();
                var release = await Apps.LatestAsync(App, true);
                if (IsDisposed) return;
                if (release == null)
                {
                    busy = false;
                    activity = null;
                    Note(Settings.T("Failed: ", "Mislukt: ") + App.Error, Theme.Danger);
                    return;
                }
                if (App.IsInstalled && !(release.Version > App.Installed))
                {
                    busy = false;
                    activity = null;
                    Note(Settings.T("You already have the latest version (v", "Je hebt al de nieuwste versie (v") + App.Installed + ").", Theme.Success);
                    return;
                }
                bool install = !App.IsInstalled;
                try
                {
                    progress = 0;
                    activity = Settings.T("Downloading… 0%", "Downloaden… 0%");
                    UpdateState();
                    owner.Say(install ? Settings.T("Installing " + App.Name + " for you!", "Ik installeer " + App.Name + " voor je!") : Settings.T("Updating " + App.Name + " for you!", "Ik werk " + App.Name + " voor je bij!"));
                    string file = await Apps.DownloadAsync(release, p =>
                    {
                        if (IsDisposed || p == progress) return;
                        progress = p;
                        activity = Settings.T("Downloading… ", "Downloaden… ") + p + "%";
                        Invalidate();
                    });
                    progress = -1;
                    if (App.Self)
                    {
                        activity = Settings.T("Restarting Icarus…", "Icarus wordt opnieuw gestart…");
                        UpdateState();
                        owner.SelfUpdate(file);
                        return;
                    }
                    activity = install ? Settings.T("Installing…", "Installeren…") : Settings.T("Updating…", "Bijwerken…");
                    UpdateState();
                    await Apps.RunAsync(file, null);
                    if (IsDisposed) return;
                    Apps.Detect(App);
                    busy = false;
                    activity = null;
                    if (App.IsInstalled && App.Installed >= release.Version)
                    {
                        Note(install ? Settings.T("Installed!", "Geïnstalleerd!") : Settings.T("Updated to v", "Bijgewerkt naar v") + App.Installed + "!", Theme.Success);
                        owner.Say(App.Name + Settings.T(" is ready!", " is klaar!"));
                    }
                    else Note(Settings.T("The installation did not finish.", "De installatie is niet afgerond."), Theme.Danger);
                }
                catch (Exception e)
                {
                    if (IsDisposed) return;
                    busy = false;
                    progress = -1;
                    activity = null;
                    Note(Settings.T("Failed: ", "Mislukt: ") + (e is System.Net.WebException ? Settings.T("no connection to GitHub", "geen verbinding met GitHub") : e.Message), Theme.Danger);
                }
            }

            void Note(string text, Color color)
            {
                note = text;
                noteColor = color;
                UpdateState();
            }

            public void UpdateState()
            {
                bool installed = App.IsInstalled;
                if (App.Self)
                {
                    main.Visible = true;
                    main.Text = Settings.T("Update", "Bijwerken");
                    main.Primary = App.UpdateAvailable;
                    second.Visible = false;
                }
                else if (installed)
                {
                    main.Visible = second.Visible = true;
                    main.Text = Settings.T("Open", "Openen");
                    second.Text = Settings.T("Update", "Bijwerken");
                    main.Primary = !App.UpdateAvailable;
                    second.Primary = App.UpdateAvailable;
                }
                else
                {
                    main.Visible = true;
                    second.Visible = false;
                    main.Text = Settings.T("Install", "Installeren");
                    main.Primary = true;
                }
                main.Enabled = second.Enabled = !busy;
                main.Width = Math.Max(Theme.S(104), main.PreferredWidth());
                second.Width = Math.Max(Theme.S(104), second.PreferredWidth());
                int right = Width - Theme.S(16), top = (Height - main.Height) / 2;
                main.Location = new Point(right - main.Width, top);
                second.Location = new Point(main.Left - Theme.S(8) - second.Width, top);
                AccessibleDescription = Status();
                Invalidate();
            }

            string Status()
            {
                if (activity != null) return activity;
                if (note != null) return note;
                string latest = App.Latest != null ? "v" + App.Latest.Version : null;
                string version = "v" + App.Installed;
                string update = Settings.T("Update available: ", "Update beschikbaar: ") + latest + Settings.T(" (you have ", " (je hebt ") + version + ")";
                string searching = Settings.T(" · checking for updates…", " · zoeken naar updates…");
                string state = App.Latest != null ? " · up-to-date" : App.Error != null ? " · " + App.Error : "";
                if (App.Self)
                {
                    if (App.UpdateAvailable) return update;
                    return Settings.T("Running · ", "Draait nu · ") + version + (checking ? searching : state);
                }
                if (App.IsInstalled)
                {
                    if (App.UpdateAvailable) return update;
                    return version + (checking ? searching : state);
                }
                string missing = Settings.T("Not installed", "Niet geïnstalleerd");
                if (checking) return missing + Settings.T(" · checking…", " · zoeken…");
                return missing + (latest != null ? Settings.T(" · latest ", " · nieuwste ") + latest : App.Error != null ? " · " + App.Error : "");
            }

            Color StatusColor()
            {
                if (activity != null) return Theme.AccentInk;
                if (note != null) return noteColor;
                if (App.UpdateAvailable) return Theme.AccentInk;
                if (App.IsInstalled && App.Latest != null) return Theme.Success;
                return Theme.Muted;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Theme.Page);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                var r = new RectangleF(0, 0, Width - 1, Height - 1);
                Theme.FillRounded(g, Theme.Surface, r, Theme.S(12));
                Theme.StrokeRounded(g, Theme.Line, r, Theme.S(12), Theme.S(1));
                int icon = Theme.S(46), left = Theme.S(16);
                if (App.Logo != null) g.DrawImage(App.Logo, left, (Height - icon) / 2, icon, icon);
                int tx = left + icon + Theme.S(14);
                int textRight = (second.Visible ? second.Left : main.Left) - Theme.S(12);
                var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                using (var nameFont = Theme.SemiboldFont(15))
                using (var small = Theme.UiFont(12.5f))
                {
                    TextRenderer.DrawText(g, App.Name, nameFont, new Rectangle(tx, Theme.S(11), textRight - tx, Theme.S(22)), Theme.Text, flags);
                    TextRenderer.DrawText(g, App.Description, small, new Rectangle(tx, Theme.S(33), textRight - tx, Theme.S(18)), Theme.Muted, flags);
                    TextRenderer.DrawText(g, Status(), small, new Rectangle(tx, Theme.S(52), textRight - tx, Theme.S(18)), StatusColor(), flags);
                }
                if (progress >= 0)
                {
                    var track = new RectangleF(tx, Height - Theme.S(9), textRight - tx, Theme.S(3));
                    Theme.FillRounded(g, Theme.LineSoft, track, Theme.S(1.5));
                    Theme.FillRounded(g, Theme.Brand, new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * progress / 100f), track.Height), Theme.S(1.5));
                }
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                UpdateState();
            }
        }
    }
}