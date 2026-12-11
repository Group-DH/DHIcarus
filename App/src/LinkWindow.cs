/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Media;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class AcceptDialog : DhDialog
    {
        readonly Action<bool> answer;
        readonly DhButton allow, deny;
        readonly Timer countdown = new Timer { Interval = 1000 };
        readonly string code;
        readonly Rectangle codeBox;
        int left = 30;
        bool answered;

        public AcceptDialog(string title, string code, Action<bool> answer)
        {
            this.answer = answer;
            this.code = code;
            Text = Settings.T("Connection request", "Verbindingsverzoek", "Demande de connexion", "Verbindungsanfrage");
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            int pad = Theme.S(26), width = Theme.S(460), inner = width - pad * 2;

            var heading = MakeLabel(Settings.T("Connection request", "Verbindingsverzoek", "Demande de connexion", "Verbindungsanfrage"), Theme.UiFont(21, FontStyle.Bold), Theme.Title);
            heading.SetBounds(pad, Theme.S(24), inner, Theme.S(30));
            var who = MakeLabel(title + Settings.T(" wants to use this computer as an extra screen.", " wil deze computer gebruiken als extra scherm.", " veut utiliser cet ordinateur comme écran supplémentaire.", " möchte diesen Computer als zusätzlichen Bildschirm verwenden."), Theme.UiFont(14), Theme.Text);
            who.SetBounds(pad, Theme.S(62), inner, Theme.S(42));
            codeBox = new Rectangle(pad, Theme.S(112), inner, Theme.S(84));
            var warn = MakeLabel(Settings.T("Only allow this if the other computer shows the same code. While connected, the keyboard and mouse of this computer are paused. Touch keeps working. Press Esc 3 times to stop.",
                "Sta dit alleen toe als de andere computer dezelfde code toont. Tijdens de verbinding zijn het toetsenbord en de muis van deze computer gepauzeerd. Aanraken blijft werken. Druk 3× op Esc om te stoppen.",
                "N'autorisez ceci que si l'autre ordinateur affiche le même code. Pendant la connexion, le clavier et la souris de cet ordinateur sont en pause. Le tactile reste actif. Appuyez 3 fois sur Échap pour arrêter.",
                "Erlaube dies nur, wenn der andere Computer denselben Code zeigt. Während der Verbindung sind Tastatur und Maus dieses Computers pausiert. Touch funktioniert weiter. Drücke 3× Esc zum Beenden."), Theme.UiFont(13), Theme.Muted);
            warn.SetBounds(pad, Theme.S(208), inner, Theme.S(76));

            allow = new DhButton(Settings.T("Allow", "Toestaan", "Autoriser", "Erlauben"), true);
            allow.Width = Math.Max(Theme.S(120), allow.PreferredWidth());
            allow.Enabled = false;
            deny = new DhButton("", false);
            deny.Width = Theme.S(150);
            int by = Theme.S(296);
            allow.Location = new Point(width - pad - allow.Width, by);
            deny.Location = new Point(allow.Left - Theme.S(10) - deny.Width, by);
            allow.Click += (s, e) => Answer(true);
            deny.Click += (s, e) => Answer(false);
            Controls.AddRange(new Control[] { heading, who, warn, deny, allow });
            ClientSize = new Size(width, by + allow.Height + pad);
            AddTitleBar();
            codeBox.Offset(0, TitleHeight);
            Tick();
            countdown.Tick += (s, e) => Tick();
            countdown.Start();
            var unlock = new Timer { Interval = 1500 };
            unlock.Tick += (s, e) => { unlock.Dispose(); if (!IsDisposed) allow.Enabled = true; };
            unlock.Start();
        }

        void Tick()
        {
            if (left <= 0) { Answer(false); return; }
            deny.Text = Settings.T("Deny", "Weigeren", "Refuser", "Ablehnen") + " (" + left + ")";
            left--;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            deny.Focus();
            try { SystemSounds.Asterisk.Play(); } catch { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Answer(false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRounded(g, Theme.Tint, codeBox, Theme.S(12));
            using (var small = Theme.UiFont(12.5f))
                TextRenderer.DrawText(g, Settings.T("Code", "Code", "Code", "Code"), small, new Rectangle(codeBox.X, codeBox.Y + Theme.S(8), codeBox.Width, Theme.S(20)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            using (var big = Theme.UiFont(32, FontStyle.Bold))
                TextRenderer.DrawText(g, code, big, new Rectangle(codeBox.X, codeBox.Y + Theme.S(24), codeBox.Width, codeBox.Height - Theme.S(28)), Theme.AccentInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        void Answer(bool yes)
        {
            if (answered) return;
            answered = true;
            countdown.Stop();
            Close();
            answer(yes);
        }

        public void Dismiss()
        {
            answered = true;
            countdown.Stop();
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            countdown.Dispose();
            base.OnFormClosed(e);
            if (!answered) { answered = true; answer(false); }
        }
    }

    sealed class Banner : LayeredForm
    {
        readonly string text;
        readonly Timer keep = new Timer { Interval = 1000 };

        public Banner(string text)
        {
            this.text = text;
            Text = "DHIcarus";
            keep.Tick += (s, e) => KeepOnTop();
        }

        protected override int ExtraExStyle { get { return 0x20; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Render();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Render();
            keep.Start();
        }

        void Render()
        {
            using (var font = Theme.SemiboldFont(14))
            {
                SizeF measured;
                using (var probe = Graphics.FromHwnd(IntPtr.Zero))
                {
                    probe.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    measured = probe.MeasureString(text, font);
                }
                int icon = Theme.S(20), height = Theme.S(42), width = (int)Math.Ceiling(measured.Width) + icon + Theme.S(56);
                var area = Screen.PrimaryScreen.WorkingArea;
                width = Math.Min(width, area.Width - Theme.S(40));
                int shadow = Theme.S(8);
                Allocate(width + shadow * 2, height + shadow * 2);
                var g = Gfx;
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = shadow; i > 0; i -= 2)
                    Theme.FillRounded(g, Color.FromArgb(10, 0, 0, 0), new RectangleF(shadow - i, shadow - i + Theme.S(2), width + i * 2, height + i * 2), height / 2f + i);
                var pill = new RectangleF(shadow, shadow, width, height);
                Theme.FillRounded(g, Color.FromArgb(245, Theme.Accent), pill, height / 2f);
                Icons.Draw(g, "screens", new RectangleF(pill.X + Theme.S(18), pill.Y + (height - icon) / 2f, icon, icon), Color.White);
                using (var b = new SolidBrush(Color.White))
                using (var format = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(text, font, b, new RectangleF(pill.X + Theme.S(18) + icon + Theme.S(10), pill.Y, width - icon - Theme.S(46), height), format);
                int x = area.Left + (area.Width - SurfaceW) / 2, y = area.Top + Theme.S(10);
                Bounds = new Rectangle(x, y, SurfaceW, SurfaceH);
                Blit(x, y);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            keep.Dispose();
            base.OnFormClosed(e);
        }
    }

    sealed class PeerList : Control
    {
        readonly Link link;
        Peer[] peers = new Peer[0];
        int hover = -1, focus, scroll;
        bool hoverButton;

        public PeerList(Link link)
        {
            this.link = link;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = Settings.T("Computers", "Computers", "Ordinateurs", "Computer");
            Font = Theme.UiFont(14);
        }

        static int Row { get { return Theme.S(58); } }
        static int Gap { get { return Theme.S(8); } }

        public void SetPeers(Peer[] next)
        {
            peers = next;
            focus = Math.Max(0, Math.Min(focus, peers.Length - 1));
            scroll = Math.Max(0, Math.Min(scroll, MaxScroll()));
            Invalidate();
        }

        int MaxScroll()
        {
            return Math.Max(0, peers.Length * (Row + Gap) - Gap - Height);
        }

        Rectangle RowBox(int i)
        {
            return new Rectangle(0, i * (Row + Gap) - scroll, Width - 1, Row);
        }

        Rectangle ButtonBox(int i)
        {
            var r = RowBox(i);
            int w = Theme.S(112), h = Theme.S(34);
            return new Rectangle(r.Right - w - Theme.S(12), r.Y + (Row - h) / 2, w, h);
        }

        bool Current(Peer peer)
        {
            return link.State != LinkState.Idle && peer.Address != null && peer.Address.Equals(link.PeerAddress);
        }

        string ButtonText(Peer peer, out bool enabled)
        {
            enabled = link.State == LinkState.Idle;
            if (!Current(peer)) return Settings.T("Connect", "Verbinden", "Connecter", "Verbinden");
            if (link.State == LinkState.Controlling || link.State == LinkState.Controlled) return Settings.T("Connected", "Verbonden", "Connecté", "Verbunden");
            return Settings.T("Waiting…", "Wachten…", "Attente…", "Warten…");
        }

        void Connect(int i)
        {
            if (i < 0 || i >= peers.Length || link.State != LinkState.Idle) return;
            link.Connect(peers[i]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color back = Parent != null ? Parent.BackColor : Theme.Page;
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (peers.Length == 0)
            {
                var box = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2) - 1, Height - Theme.S(2) - 1);
                using (var path = Theme.Rounded(box, Theme.S(12)))
                using (var pen = new Pen(Theme.Line, Theme.S(1.5)) { DashStyle = DashStyle.Dash })
                    g.DrawPath(pen, path);
                float icon = Theme.S(30);
                Icons.Draw(g, "screens", new RectangleF((Width - icon) / 2f, Height / 2f - Theme.S(52), icon, icon), Theme.Muted);
                using (var bold = Theme.SemiboldFont(14))
                    TextRenderer.DrawText(g, link.State == LinkState.Off ? Settings.T("Finding computers is turned off.", "Computers zoeken staat uit.", "La recherche d'ordinateurs est désactivée.", "Computersuche ist ausgeschaltet.") : Settings.T("Looking for other computers…", "Op zoek naar andere computers…", "Recherche d'autres ordinateurs…", "Suche nach anderen Computern…"), bold, new Rectangle(Theme.S(16), Height / 2 - Theme.S(14), Width - Theme.S(32), Theme.S(22)), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                using (var small = Theme.UiFont(12.5f))
                    TextRenderer.DrawText(g, Settings.T("Turn on “Find other computers” in Icarus on the other computer too. Both must be on the same network.", "Zet “Andere computers zoeken” ook aan in Icarus op de andere computer. Beide moeten op hetzelfde netwerk zitten.", "Activez aussi « Chercher d'autres ordinateurs » dans Icarus sur l'autre ordinateur. Les deux doivent être sur le même réseau.", "Schalte „Andere Computer suchen“ auch in Icarus auf dem anderen Computer ein. Beide müssen im selben Netzwerk sein."), small, new Rectangle(Theme.S(30), Height / 2 + Theme.S(12), Width - Theme.S(60), Theme.S(44)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return;
            }
            using (var title = Theme.SemiboldFont(14))
            using (var small = Theme.UiFont(12.5f))
            using (var label = Theme.SemiboldFont(13.5f))
            {
                for (int i = 0; i < peers.Length; i++)
                {
                    var r = RowBox(i);
                    if (r.Bottom < 0 || r.Top > Height) continue;
                    var peer = peers[i];
                    bool current = Current(peer);
                    Theme.FillRounded(g, current ? Theme.Tint : i == hover ? Theme.Hover : Theme.Surface, r, Theme.S(12));
                    Theme.StrokeRounded(g, current ? Theme.Accent : Theme.Line, r, Theme.S(12), Theme.S(1));
                    if (Focused && ShowFocusCues && i == focus)
                        Theme.StrokeRounded(g, Theme.Brand, RectangleF.Inflate(r, -Theme.S(2), -Theme.S(2)), Theme.S(10), Theme.S(2));
                    float circle = Theme.S(36);
                    var dot = new RectangleF(r.X + Theme.S(12), r.Y + (Row - circle) / 2f, circle, circle);
                    using (var b = new SolidBrush(Theme.Mix(Theme.Surface, Theme.Accent, 0.16))) g.FillEllipse(b, dot);
                    Icons.Draw(g, "screen", RectangleF.Inflate(dot, -Theme.S(8), -Theme.S(8)), Theme.AccentInk);
                    var button = ButtonBox(i);
                    int textLeft = (int)dot.Right + Theme.S(12), textWidth = button.Left - textLeft - Theme.S(10);
                    TextRenderer.DrawText(g, peer.Title, title, new Rectangle(textLeft, r.Y + Theme.S(9), textWidth, Theme.S(22)), Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, peer.Address == null ? "" : peer.Address.ToString(), small, new Rectangle(textLeft, r.Y + Theme.S(31), textWidth, Theme.S(18)), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    bool enabled;
                    string text = ButtonText(peer, out enabled);
                    bool hot = enabled && i == hover && hoverButton;
                    Color fill = current ? Theme.Surface : enabled ? (hot ? Theme.AccentHover : Theme.Accent) : Theme.Mix(Theme.Surface, Theme.Accent, 0.35);
                    Color ink = current ? Theme.AccentInk : Color.White;
                    Theme.FillRounded(g, fill, button, Theme.S(8));
                    if (current) Theme.StrokeRounded(g, Theme.Accent, button, Theme.S(8), Theme.S(1));
                    TextRenderer.DrawText(g, text, label, button, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                }
            }
        }

        int HitRow(Point p, out bool onButton)
        {
            onButton = false;
            for (int i = 0; i < peers.Length; i++)
            {
                if (!RowBox(i).Contains(p)) continue;
                onButton = ButtonBox(i).Contains(p);
                return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool onButton;
            int row = HitRow(e.Location, out onButton);
            bool enabled = false;
            if (row >= 0) ButtonText(peers[row], out enabled);
            Cursor = onButton && enabled ? DhCursors.Pointer : DhCursors.Auto;
            if (row == hover && onButton == hoverButton) return;
            hover = row;
            hoverButton = onButton;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            hoverButton = false;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            bool onButton;
            int row = HitRow(e.Location, out onButton);
            if (row < 0) return;
            focus = row;
            Focus();
            if (onButton) Connect(row);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll = Math.Max(0, Math.Min(MaxScroll(), scroll - e.Delta * Row / 120));
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (peers.Length == 0) return;
            if (e.KeyCode == Keys.Up) focus = Math.Max(0, focus - 1);
            else if (e.KeyCode == Keys.Down) focus = Math.Min(peers.Length - 1, focus + 1);
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { Connect(focus); return; }
            else return;
            var r = RowBox(focus);
            if (r.Top < 0) scroll += r.Top;
            else if (r.Bottom > Height) scroll += r.Bottom - Height;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    sealed class LinkStatus : Control
    {
        public readonly DhButton Command = new DhButton("", false);
        string head = "", body = "", code;
        Color headColor;

        public LinkStatus()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Controls.Add(Command);
            headColor = Theme.Text;
        }

        public void Set(string head, string body, string code, Color headColor, string action)
        {
            if (this.head == head && this.body == body && this.code == code && this.headColor == headColor && Command.Text == (action ?? "") && Command.Visible == (action != null)) return;
            this.head = head;
            this.body = body;
            this.code = code;
            this.headColor = headColor;
            Command.Text = action ?? "";
            Command.Visible = action != null;
            Command.Width = Math.Max(Theme.S(110), Command.PreferredWidth());
            PerformLayout();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Command.Location = new Point(Width - Command.Width - Theme.S(16), Height - Command.Height - Theme.S(14));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new RectangleF(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, Theme.Surface, box, Theme.S(12));
            Theme.StrokeRounded(g, Theme.Line, box, Theme.S(12), Theme.S(1));
            int pad = Theme.S(16);
            int codeWidth = code == null ? 0 : Theme.S(150);
            int textWidth = Width - pad * 2 - codeWidth;
            using (var bold = Theme.SemiboldFont(14.5f))
                TextRenderer.DrawText(g, head, bold, new Rectangle(pad, Theme.S(14), textWidth, Theme.S(22)), headColor, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            int bodyBottom = Command.Visible ? Command.Top - Theme.S(6) : Height - Theme.S(10);
            using (var small = Theme.UiFont(13))
                TextRenderer.DrawText(g, body, small, new Rectangle(pad, Theme.S(40), textWidth, bodyBottom - Theme.S(40)), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            if (code == null) return;
            var codeBox = new RectangleF(Width - pad - codeWidth, Theme.S(14), codeWidth, Theme.S(62));
            Theme.FillRounded(g, Theme.Tint, codeBox, Theme.S(10));
            using (var label = Theme.UiFont(11.5f))
                TextRenderer.DrawText(g, Settings.T("Code", "Code", "Code", "Code"), label, new Rectangle((int)codeBox.X, (int)codeBox.Y + Theme.S(5), (int)codeBox.Width, Theme.S(16)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            using (var big = Theme.UiFont(22, FontStyle.Bold))
                TextRenderer.DrawText(g, code, big, new Rectangle((int)codeBox.X, (int)codeBox.Y + Theme.S(20), (int)codeBox.Width, Theme.S(38)), Theme.AccentInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    sealed class LinkWindow : DhDialog
    {
        static LinkWindow open;
        static readonly int[] SideOrder = { 1, 0, 2, 3 };
        readonly Link link;
        readonly PeerList list;
        readonly LinkStatus status = new LinkStatus();
        readonly DhButton[] sides = new DhButton[4];

        public static void ShowFor(Link link)
        {
            if (open != null && !open.IsDisposed)
            {
                if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal;
                open.Activate();
                return;
            }
            open = new LinkWindow(link);
            open.Show();
            open.Activate();
        }

        public static void CloseOpen()
        {
            if (open != null && !open.IsDisposed) open.Close();
            open = null;
        }

        static string SideName(int side)
        {
            switch (side)
            {
                case 1: return Settings.T("Left", "Links", "Gauche", "Links");
                case 2: return Settings.T("Above", "Boven", "Au-dessus", "Oben");
                case 3: return Settings.T("Below", "Onder", "En dessous", "Unten");
                default: return Settings.T("Right", "Rechts", "Droite", "Rechts");
            }
        }

        static string EdgeName(int side)
        {
            switch (side)
            {
                case 1: return Settings.T("left", "linker", "gauche", "linken");
                case 2: return Settings.T("top", "boven", "haut", "oberen");
                case 3: return Settings.T("bottom", "onder", "bas", "unteren");
                default: return Settings.T("right", "rechter", "droit", "rechten");
            }
        }

        LinkWindow(Link link)
        {
            this.link = link;
            Text = Settings.T("Other computers", "Andere computers", "Autres ordinateurs", "Andere Computer");
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            int pad = Theme.S(26), width = Theme.S(520), inner = width - pad * 2;

            var heading = MakeLabel(Text, Theme.UiFont(21, FontStyle.Bold), Theme.Title);
            heading.SetBounds(pad, Theme.S(24), inner, Theme.S(30));
            var sub = MakeLabel(Settings.T("Use the screens of another computer as an extension of your desktop. Your mouse and keyboard move along.", "Gebruik de schermen van een andere computer als verlenging van je bureaublad. Je muis en toetsenbord gaan mee.", "Utilisez les écrans d'un autre ordinateur comme extension de votre bureau. Votre souris et votre clavier suivent.", "Nutze die Bildschirme eines anderen Computers als Erweiterung deines Desktops. Maus und Tastatur wandern mit."), Theme.UiFont(13.5f), Theme.Muted);
            sub.SetBounds(pad, Theme.S(58), inner, Theme.S(40));

            list = new PeerList(link);
            list.SetBounds(pad, Theme.S(108), inner, Theme.S(58) * 3 + Theme.S(8) * 2);

            var where = MakeLabel(Settings.T("Where is the other screen?", "Waar staat het andere scherm?", "Où se trouve l'autre écran ?", "Wo steht der andere Bildschirm?"), Theme.SemiboldFont(14), Theme.Text);
            where.SetBounds(pad, list.Bottom + Theme.S(20), inner, Theme.S(22));
            int gap = Theme.S(8), sideWidth = (inner - gap * 3) / 4, sideTop = where.Bottom + Theme.S(8);
            for (int i = 0; i < 4; i++)
            {
                int side = SideOrder[i];
                var button = new DhButton(SideName(side), side == Settings.LinkSide);
                button.SetBounds(pad + i * (sideWidth + gap), sideTop, sideWidth, Theme.S(34));
                button.Click += (s, e) => PickSide(side);
                sides[i] = button;
            }

            status.SetBounds(pad, sideTop + Theme.S(34) + Theme.S(20), inner, Theme.S(128));
            status.Command.Click += (s, e) => link.Disconnect();

            Controls.AddRange(new Control[] { heading, sub, list, where, status });
            Controls.AddRange(sides);
            ClientSize = new Size(width, status.Bottom + pad);
            AddTitleBar();
            link.Changed += Sync;
            Sync();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            list.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        void PickSide(int side)
        {
            if (link.State == LinkState.Controlling || link.State == LinkState.Calling) return;
            Settings.LinkSide = side;
            Settings.Save();
            Sync();
        }

        void Sync()
        {
            if (IsDisposed) return;
            var state = link.State;
            list.SetPeers(link.Peers);
            bool locked = state == LinkState.Controlling || state == LinkState.Calling;
            for (int i = 0; i < 4; i++)
            {
                sides[i].Primary = SideOrder[i] == Settings.LinkSide;
                sides[i].Enabled = !locked;
            }
            string peer = link.PeerTitle ?? "";
            switch (state)
            {
                case LinkState.Off:
                    status.Set(Settings.T("Finding computers is turned off", "Computers zoeken staat uit", "La recherche d'ordinateurs est désactivée", "Computersuche ist ausgeschaltet"), link.Error ?? Settings.T("Turn on “Find other computers” in the Icarus menu.", "Zet “Andere computers zoeken” aan in het Icarus-menu.", "Activez « Chercher d'autres ordinateurs » dans le menu d'Icarus.", "Schalte „Andere Computer suchen“ im Icarus-Menü ein."), null, link.Error != null ? Theme.Danger : Theme.Text, null);
                    break;
                case LinkState.Calling:
                    status.Set(link.Code == null ? Settings.T("Connecting with ", "Verbinden met ", "Connexion à ", "Verbinde mit ") + peer + "…" : Settings.T("Waiting for ", "Wachten op ", "En attente de ", "Warte auf ") + peer,
                        link.Code == null ? Settings.T("Setting up a secure connection.", "Een beveiligde verbinding opzetten.", "Établissement d'une connexion sécurisée.", "Sichere Verbindung wird aufgebaut.") : Settings.T("Accept on the other computer and check that it shows the same code.", "Accepteer op de andere computer en kijk of die dezelfde code toont.", "Acceptez sur l'autre ordinateur et vérifiez qu'il affiche le même code.", "Bestätige auf dem anderen Computer und prüfe, ob er denselben Code zeigt."),
                        link.Code, Theme.Text, Settings.T("Cancel", "Annuleren", "Annuler", "Abbrechen"));
                    break;
                case LinkState.Asking:
                    status.Set(peer.Length > 0 ? peer + Settings.T(" wants to connect", " wil verbinden", " veut se connecter", " möchte sich verbinden") : Settings.T("Someone wants to connect", "Iemand wil verbinden", "Quelqu'un veut se connecter", "Jemand möchte sich verbinden"),
                        Settings.T("Answer in the request window.", "Antwoord in het venster met het verzoek.", "Répondez dans la fenêtre de demande.", "Antworte im Anfragefenster."), link.Code, Theme.Text, null);
                    break;
                case LinkState.Controlling:
                    status.Set(Settings.T("Connected with ", "Verbonden met ", "Connecté à ", "Verbunden mit ") + peer,
                        Settings.T("Move your mouse past the " + EdgeName(Settings.LinkSide) + " edge of your screen to go there. Your keyboard and clipboard follow.", "Schuif je muis over de " + EdgeName(Settings.LinkSide) + " rand van je scherm om erheen te gaan. Je toetsenbord en klembord gaan mee.", "Glissez la souris au-delà du bord " + EdgeName(Settings.LinkSide) + " de votre écran pour y aller. Le clavier et le presse-papiers suivent.", "Schiebe die Maus über den " + EdgeName(Settings.LinkSide) + " Rand deines Bildschirms, um dorthin zu wechseln. Tastatur und Zwischenablage folgen."),
                        null, Theme.Success, Settings.T("Disconnect", "Verbreken", "Déconnecter", "Trennen"));
                    break;
                case LinkState.Controlled:
                    status.Set(peer + Settings.T(" is using this computer", " gebruikt deze computer", " utilise cet ordinateur", " verwendet diesen Computer"),
                        Settings.T("The keyboard and mouse of this computer are paused. Press Esc 3 times to stop.", "Het toetsenbord en de muis van deze computer zijn gepauzeerd. Druk 3× op Esc om te stoppen.", "Le clavier et la souris de cet ordinateur sont en pause. Appuyez 3 fois sur Échap pour arrêter.", "Tastatur und Maus dieses Computers sind pausiert. Drücke 3× Esc zum Beenden."),
                        null, Theme.Success, Settings.T("Disconnect", "Verbreken", "Déconnecter", "Trennen"));
                    break;
                default:
                    if (link.Error != null)
                        status.Set(Settings.T("Not connected", "Niet verbonden", "Non connecté", "Nicht verbunden"), link.Error, null, Theme.Danger, null);
                    else
                        status.Set(Settings.T("Ready", "Klaar", "Prêt", "Bereit"), Settings.T("Pick a computer and press Connect. The other computer has to accept, and both show the same code.", "Kies een computer en druk op Verbinden. De andere computer moet accepteren, en beide tonen dezelfde code.", "Choisissez un ordinateur et appuyez sur Connecter. L'autre ordinateur doit accepter, et les deux affichent le même code.", "Wähle einen Computer und drücke Verbinden. Der andere Computer muss zustimmen, und beide zeigen denselben Code."), null, Theme.Text, null);
                    break;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            link.Changed -= Sync;
            if (open == this) open = null;
            base.OnFormClosed(e);
        }
    }
}