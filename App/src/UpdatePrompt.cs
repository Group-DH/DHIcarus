/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DHIcarus
{
    // The little window Icarus shows by himself when one of your DH apps has an update: yes or no.
    sealed class UpdatePrompt : Form
    {
        readonly DhApp app;
        readonly Release release;
        readonly Action<string> say;
        readonly Action<string> selfUpdate;
        readonly DhButton yes, no;
        readonly Timer expire = new Timer { Interval = 120000 };
        string title, text;
        Color textColor;
        int progress = -1;
        bool busy;

        public UpdatePrompt(DhApp app, Release release, Action<string> say, Action<string> selfUpdate)
        {
            this.app = app;
            this.release = release;
            this.say = say;
            this.selfUpdate = selfUpdate;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.Page;
            Font = Theme.UiFont(14);
            Text = app.Name;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            ClientSize = new Size(Theme.S(340), Theme.S(132));
            title = Settings.T("Update ", "") + app.Name + Settings.T("?", " bijwerken?");
            text = "v" + release.Version + Settings.T(" is out, you have v", " is uit, je hebt v") + app.Installed + ".";
            textColor = Theme.Muted;

            no = new DhButton(Settings.T("Not now", "Niet nu"), false);
            yes = new DhButton(Settings.T("Update", "Bijwerken"), true);
            no.Width = Math.Max(Theme.S(96), no.PreferredWidth());
            yes.Width = Math.Max(Theme.S(96), yes.PreferredWidth());
            int pad = Theme.S(16), top = ClientSize.Height - pad - yes.Height;
            yes.Location = new Point(ClientSize.Width - pad - yes.Width, top);
            no.Location = new Point(yes.Left - Theme.S(8) - no.Width, top);
            yes.Click += (s, e) => Go();
            no.Click += (s, e) => Close();
            Controls.Add(no);
            Controls.Add(yes);
            expire.Tick += (s, e) => { if (!busy) Close(); };
            expire.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DhMenu.Style(Handle);
        }

        // Shows the window just above Icarus, kept on his screen.
        public void ShowNear(double x, double top)
        {
            var area = Screen.FromPoint(new Point((int)x, (int)top)).WorkingArea;
            int left = (int)Math.Max(area.Left + 8, Math.Min(area.Right - Width - 8, x - Width / 2.0));
            int y = (int)(top - Height - Theme.S(12));
            if (y < area.Top + 8) y = (int)Math.Min(area.Bottom - Height - 8, top + Theme.S(12));
            Location = new Point(left, y);
            Show();
        }

        async void Go()
        {
            if (busy) return;
            busy = true;
            yes.Enabled = no.Enabled = false;
            textColor = Theme.AccentInk;
            Status(Settings.T("Downloading… 0%", "Downloaden… 0%"), 0);
            if (say != null) say(Settings.T("Updating " + app.Name + " for you!", "Ik werk " + app.Name + " voor je bij!"));
            try
            {
                string file = await Apps.DownloadAsync(release, p =>
                {
                    if (!IsDisposed && p != progress) Status(Settings.T("Downloading… ", "Downloaden… ") + p + "%", p);
                });
                if (app.Self)
                {
                    Status(Settings.T("Restarting Icarus…", "Icarus wordt opnieuw gestart…"), -1);
                    if (selfUpdate != null) selfUpdate(file);
                    return;
                }
                Status(Settings.T("Updating…", "Bijwerken…"), -1);
                await Apps.RunAsync(file, null);
                Apps.Detect(app);
                if (IsDisposed) return;
                bool done = app.IsInstalled && app.Installed >= release.Version;
                textColor = done ? Theme.Success : Theme.Danger;
                Status(done ? Settings.T("Updated to v", "Bijgewerkt naar v") + app.Installed + "!" : Settings.T("The update did not finish.", "De update is niet afgerond."), -1);
                if (done && say != null) say(app.Name + Settings.T(" is up to date!", " is up-to-date!"));
                Finish(done);
            }
            catch (Exception e)
            {
                if (IsDisposed) return;
                textColor = Theme.Danger;
                Status(Settings.T("Failed: ", "Mislukt: ") + (e is System.Net.WebException ? Settings.T("no connection to GitHub", "geen verbinding met GitHub") : e.Message), -1);
                Finish(false);
            }
        }

        void Status(string value, int percent)
        {
            text = value;
            progress = percent;
            Invalidate();
        }

        // Leaves only a close button, and closes by itself after a success.
        void Finish(bool success)
        {
            busy = false;
            yes.Visible = false;
            no.Text = Settings.T("Close", "Sluiten");
            no.Width = Math.Max(Theme.S(96), no.PreferredWidth());
            no.Left = ClientSize.Width - Theme.S(16) - no.Width;
            no.Enabled = true;
            if (success)
            {
                var later = new Timer { Interval = 3000 };
                later.Tick += (s, e) => { later.Dispose(); if (!IsDisposed) Close(); };
                later.Start();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, 0, ClientSize.Width, Theme.S(3));
            int pad = Theme.S(16), icon = Theme.S(40);
            if (app.Logo != null) g.DrawImage(app.Logo, pad, Theme.S(20), icon, icon);
            int tx = pad + icon + Theme.S(12), width = ClientSize.Width - tx - pad;
            var flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            using (var bold = Theme.SemiboldFont(15))
            using (var small = Theme.UiFont(13))
            {
                TextRenderer.DrawText(g, title, bold, new Rectangle(tx, Theme.S(18), width, Theme.S(22)), Theme.Text, flags);
                TextRenderer.DrawText(g, text, small, new Rectangle(tx, Theme.S(41), width, Theme.S(20)), textColor, flags);
            }
            if (progress >= 0)
            {
                var track = new RectangleF(tx, Theme.S(66), width, Theme.S(3));
                Theme.FillRounded(g, Theme.LineSoft, track, Theme.S(1.5));
                Theme.FillRounded(g, Theme.Brand, new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * progress / 100f), track.Height), Theme.S(1.5));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) expire.Dispose();
            base.Dispose(disposing);
        }
    }
}