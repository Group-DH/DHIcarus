/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class PetContext : ApplicationContext
    {
        static readonly float[] Sizes = { 0.25f, 0.35f, 0.5f };
        static readonly string[][] SizeNames = { new[] { "Small", "Klein", "Petit", "Klein" }, new[] { "Normal", "Normaal", "Normal", "Normal" }, new[] { "Large", "Groot", "Grand", "Groß" } };

        enum Kind { Chat, Tag, Ride }

        sealed class Talk
        {
            public Kind Kind;
            public Pet A, B;
            public int Rounds;
            public double Until;
            public string[] Lines;
            public int Index;
            public double Next = -1;
        }

        readonly List<Pet> pets = new List<Pet>();
        readonly Random rnd = new Random();
        readonly DhMenu menu = new DhMenu();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon tray;
        readonly Control invoker = new Control();
        readonly EventWaitHandle quitSignal;
        FileSystemWatcher themeWatcher;
        readonly Senses senses;
        readonly Activity activity;
        readonly Summon summon;
        MailStatus mail;
        int lastUnread = -1;
        long lastTerminal = -1;
        double nextMoment = 8, nextCodeQuip, nextHotLine, nextActivityLine = 20;
        IntPtr lastForeign, lastForeground;
        readonly HashSet<string> announced = new HashSet<string>();
        List<Ledge> ledges = new List<Ledge>();
        double last, housekeeping, scan, nextTalk, nextUpdateCheck, greetAt;
        string greeting;
        bool quitting;
        Pet menuTarget;
        readonly AppsPanel panel;
        readonly Link link;
        Talk talk;
        IntPtr socialWindow;
        string socialSite;
        double socialSince = -1, nextSocialCheck, nextSocialLine = 60, socialRest;
        bool locating;
        Pet chaser;

        public PetContext(bool updated, bool installed, Point? drop)
        {
            invoker.CreateControl();
            Share.RestoreCursor();
            panel = new AppsPanel(SelfUpdate);
            link = new Link(invoker);
            link.Notice += text => Speak(Helper(), text, 4);
            var icon = new Icon(Icon.ExtractAssociatedIcon(Application.ExecutablePath), SystemInformation.SmallIconSize);
            menu.Opening += (s, e) => { LayeredForm.Paused = true; BuildMenu(); e.Cancel = false; };
            menu.Closed += (s, e) =>
            {
                menuTarget = null;
                LayeredForm.Paused = false;
                invoker.BeginInvoke(new Action(RestoreFocus));
            };
            tray = new NotifyIcon { Icon = icon, Text = "DHIcarus", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) foreach (var pet in pets.ToArray()) pet.Cheer();
            };
            tray.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenApps(null); };

            quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Installer.QuitName);
            ThreadPool.RegisterWaitForSingleObject(quitSignal, (s, timedOut) =>
            {
                try { invoker.BeginInvoke(new Action(Quit)); } catch { }
            }, null, -1, true);

            WatchTheme();
            senses = new Senses();
            senses.Copied += Copied;
            senses.BatteryChanged += BatteryChanged;
            senses.HotChanged += HotChanged;
            senses.OnlineChanged += OnlineChanged;
            senses.Returned += Returned;
            activity = new Activity();
            activity.CopyChanged += CopyChanged;
            activity.WritingChanged += WritingChanged;
            activity.MusicChanged += MusicChanged;
            var mailNow = GroupStatus.Mail();
            if (mailNow != null && mailNow.Fresh) { mail = mailNow; lastUnread = mailNow.Unread; }
            var terminalNow = GroupStatus.Terminal();
            if (terminalNow != null) lastTerminal = terminalNow.Id;
            AddPet();
            summon = new Summon();
            summon.Requested += Summoned;
            if (drop.HasValue) pets[0].DropFrom(drop.Value);
            greeting = updated ? Settings.T("I've been updated to v", "Ik ben bijgewerkt naar v", "J'ai été mis à jour vers v", "Ich wurde aktualisiert auf v") + Apps.Own + "!"
                : installed ? Lines.Greeting() + Settings.T(" Double-click me for the DH apps.", " Dubbelklik op mij voor de DH apps.", " Double-cliquez sur moi pour les apps DH.", " Doppelklicke auf mich für die DH-Apps.")
                : Lines.Greeting();
            greetAt = 2.5;
            nextTalk = 50 + rnd.NextDouble() * 60;
            nextUpdateCheck = 30;
            timer.Interval = 15;
            timer.Tick += (s, e) => Tick();
            timer.Start();
            if (Settings.Link) link.Start();
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, now - last);
            last = now;
            if (dt <= 0) return;
            TrackForeground();
            housekeeping += dt;
            bool check = housekeeping >= 1;
            if (check) housekeeping = 0;
            bool fullscreen = check && FullscreenAppOpen();
            scan += dt;
            if (scan >= 0.3)
            {
                scan = 0;
                ledges = Settings.Roam ? Surfaces.Scan() : new List<Ledge>();
            }
            activity.Step(dt);
            WatchSocial(now);
            ShareActivity();
            foreach (var pet in pets.ToArray()) pet.Step(dt, check, fullscreen, ledges);
            panel.Step(dt);
            if (check) panel.KeepOnTop();

            if (greeting != null && now >= greetAt)
            {
                if (Settings.Talk && pets.Count > 0) pets[0].Say(greeting, 4.5);
                greeting = null;
            }
            Conversations(now);
            if (check)
            {
                senses.Step(1);
                Reminders();
                Moments(now);
            }
            if (now >= nextUpdateCheck)
            {
                nextUpdateCheck = now + 3 * 3600;
                CheckUpdates();
            }
        }

        static bool FullscreenAppOpen()
        {
            int state;
            if (Native.SHQueryUserNotificationState(out state) != 0) return false;
            return state == 2 || state == 3 || state == 4;
        }

        void Conversations(double now)
        {
            if (talk == null)
            {
                if (now < nextTalk || pets.Count < 2) return;
                nextTalk = now + 40 + rnd.NextDouble() * 80;
                var free = pets.FindAll(p => p.Free);
                for (int i = 0; i < free.Count; i++)
                    for (int j = i + 1; j < free.Count; j++)
                    {
                        Pet a = free[i], b = free[j];
                        if (a.Surface != b.Surface || Math.Abs(a.FootY - b.FootY) > 4) continue;
                        if (!Screen.FromPoint(new Point((int)a.Cx, (int)a.FootY - 4)).Equals(Screen.FromPoint(new Point((int)b.Cx, (int)b.FootY - 4)))) continue;
                        if (Math.Abs(a.Cx - b.Cx) > 1400 * Theme.Dpi) continue;
                        double pick = rnd.NextDouble();
                        if (pick < 0.55 && Settings.Talk)
                        {
                            talk = new Talk { Kind = Kind.Chat, A = a, B = b, Lines = Lines.Talks[rnd.Next(Lines.Talks.Length)] };
                            a.Meet(b);
                            b.Meet(a);
                        }
                        else if (pick < 0.8 || !Settings.Roam)
                        {
                            talk = new Talk { Kind = Kind.Tag, A = a, B = b, Until = now + 35 };
                            a.StartTag(b, true);
                            b.StartTag(a, false);
                            Speak(a, Quips.TagStart(), 1.8);
                        }
                        else
                        {
                            talk = new Talk { Kind = Kind.Ride, A = a, B = b, Until = now + 40 };
                            a.ClimbOn(b);
                            Speak(a, Quips.AskRide(), 1.8);
                        }
                        return;
                    }
                return;
            }
            Pet x = talk.A, y = talk.B;
            if (talk.Kind == Kind.Tag) { PlayTag(now); return; }
            if (talk.Kind == Kind.Ride)
            {
                if (x.IsDisposed || y.IsDisposed || !y.Carrying || now > talk.Until)
                {
                    if (!y.IsDisposed && now > talk.Until && y.Carrying) y.Cheer();
                    talk = null;
                }
                return;
            }
            if (x.IsDisposed || y.IsDisposed || x.Partner != y || y.Partner != x)
            {
                if (!x.IsDisposed && x.Partner == y) x.EndMeet(false);
                if (!y.IsDisposed && y.Partner == x) y.EndMeet(false);
                talk = null;
                return;
            }
            if (!x.Chatting || !y.Chatting) return;
            if (talk.Next < 0) talk.Next = now + 0.4;
            if (now < talk.Next) return;
            if (talk.Index < talk.Lines.Length)
            {
                var speaker = talk.Index % 2 == 0 ? x : y;
                speaker.Say(Lines.Personal(talk.Lines[talk.Index]), 1.9);
                talk.Index++;
                talk.Next = now + 2.0;
            }
            else
            {
                x.EndMeet(true);
                y.EndMeet(true);
                x.HighFive(y.Cx >= x.Cx ? 1 : -1);
                y.HighFive(x.Cx >= y.Cx ? 1 : -1);
                talk = null;
            }
        }

        void PlayTag(double now)
        {
            Pet chaser = talk.Rounds % 2 == 0 ? talk.A : talk.B, runner = chaser == talk.A ? talk.B : talk.A;
            if (chaser.IsDisposed || runner.IsDisposed || !chaser.Tagging || !runner.Tagging)
            {
                if (!chaser.IsDisposed) chaser.EndTag();
                if (!runner.IsDisposed) runner.EndTag();
                talk = null;
                return;
            }
            if (now > talk.Until || talk.Rounds >= 4)
            {
                chaser.EndTag();
                runner.EndTag();
                chaser.Cheer();
                runner.Cheer();
                Speak(runner, Quips.TagOver(), 2);
                talk = null;
                return;
            }
            if (Math.Abs(chaser.Cx - runner.Cx) > 62 * chaser.PetScale) return;
            chaser.SwapTag();
            runner.SwapTag();
            talk.Rounds++;
            Speak(chaser, Quips.Tagged(rnd), 1.4);
        }

        void Speak(Pet pet, string text, double seconds)
        {
            if (Settings.Talk && pet != null && !pet.IsDisposed && !string.IsNullOrEmpty(text)) pet.Say(text, seconds);
        }

        Pet Helper()
        {
            return pets.Find(p => p.Free && !p.Hidden) ?? pets.Find(p => !p.Hidden && !p.Attending && !p.Tagging);
        }

        void SharedChanged(string name)
        {
            if (quitting) return;
            if (string.Equals(name, Settings.SharedThemeFile, StringComparison.OrdinalIgnoreCase)) SharedThemeChanged();
            else if (string.Equals(name, Settings.SharedLanguageFile, StringComparison.OrdinalIgnoreCase)) SharedLanguageChanged();
            else if (string.Equals(name, GroupStatus.MailFile, StringComparison.OrdinalIgnoreCase)) MailChanged();
            else if (string.Equals(name, GroupStatus.TerminalFile, StringComparison.OrdinalIgnoreCase)) TerminalChanged();
        }

        void MailChanged()
        {
            var status = GroupStatus.Mail();
            if (status == null || !status.Fresh) return;
            mail = status;
            string count = status.Unread > 9 ? "9+" : status.Unread.ToString();
            if (status.Unread == 0) foreach (var p in pets) p.Unhold(Prop.Envelope);
            else
            {
                foreach (var p in pets) if (p.Holding(Prop.Envelope)) p.Hold(Prop.Envelope, count, 90, OpenMail);
                if (lastUnread >= 0 && status.Unread > lastUnread)
                {
                    var pet = Helper();
                    if (pet != null)
                    {
                        pet.Hold(Prop.Envelope, count, 90, OpenMail);
                        pet.Cheer();
                        Speak(pet, Quips.NewMail(status.Unread - lastUnread), 3.5);
                    }
                }
            }
            lastUnread = status.Unread;
        }

        void Reminders()
        {
            if (mail == null || !mail.Fresh) return;
            foreach (var meeting in mail.Meetings)
            {
                double minutes = (meeting.Start - DateTime.UtcNow).TotalMinutes;
                if (minutes > 5 || minutes < -1 || announced.Contains("meet:" + meeting.Id)) continue;
                var pet = Helper();
                if (pet == null) return;
                announced.Add("meet:" + meeting.Id);
                pet.Hold(Prop.Sign, meeting.Start.ToLocalTime().ToString("HH:mm"), Math.Max(30, minutes * 60 + 60), OpenMail);
                pet.Cheer();
                Speak(pet, Quips.Meeting(meeting.Title, (int)Math.Ceiling(Math.Max(0, minutes))), 5);
                return;
            }
        }

        void TerminalChanged()
        {
            var status = GroupStatus.Terminal();
            if (status == null || status.Id == lastTerminal) return;
            lastTerminal = status.Id;
            if ((DateTime.UtcNow - status.At).TotalSeconds > 90) return;
            var pet = Helper();
            if (pet == null) return;
            pet.Thumbs(status.Ok);
            Speak(pet, Quips.CommandDone(status.Ok, status.Seconds, rnd), 3.5);
        }

        void OpenMail()
        {
            var app = Apps.All[1];
            Apps.Detect(app);
            var pet = Helper();
            if (!app.IsInstalled) { Speak(pet, Quips.Missing(app.Name), 3); return; }
            try { Process.Start(new ProcessStartInfo(app.Exe) { UseShellExecute = true }); } catch { }
        }

        void Dropped(Pet pet, string path, bool terminal)
        {
            string folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(folder)) return;
            if (folder.EndsWith("\\")) folder += ".";
            var app = Apps.All[terminal ? 2 : 0];
            Apps.Detect(app);
            if (!app.IsInstalled) { Speak(pet, Quips.Missing(app.Name), 3); return; }
            try
            {
                Process.Start(new ProcessStartInfo(app.Exe, (terminal ? "--cwd " : "") + "\"" + folder + "\"") { UseShellExecute = true });
                pet.Cheer();
                Speak(pet, terminal ? Quips.OpenInTerminal() : Quips.OpenInFile(), 2.2);
            }
            catch { }
        }

        void Copied(string text)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (!Settings.Talk || now < nextCodeQuip) return;
            var pet = pets.Find(p => p.Free && !p.Hidden);
            if (pet == null || rnd.NextDouble() > 0.45) return;
            string line = Quips.Code(text, rnd);
            if (line == null) return;
            nextCodeQuip = now + 150;
            pet.Cheer();
            pet.Say(line, 4);
        }

        void ShareActivity()
        {
            var main = pets.Find(p => !p.Hidden);
            foreach (var pet in pets)
            {
                pet.Music = activity.Music;
                pet.Copying = activity.Copying && pet == main;
                pet.CopyProgress = activity.Progress;
                pet.Writing = activity.Writing && pet == main;
                pet.OnSocial = socialSince >= 0 && !pet.Chasing;
            }
        }

        void WatchSocial(double now)
        {
            if (now < nextSocialCheck) return;
            nextSocialCheck = now + 0.5;
            if (chaser != null && (chaser.IsDisposed || !chaser.Chasing)) chaser = null;
            var fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero && IsOurs(fg)) return;
            string site = Social.Site(fg);
            if (site == null)
            {
                if (chaser != null) chaser.CancelChase();
                chaser = null;
                socialSince = -1;
                socialWindow = IntPtr.Zero;
                return;
            }
            if (fg != socialWindow || site != socialSite)
            {
                if (chaser != null) chaser.CancelChase();
                chaser = null;
                socialWindow = fg;
                socialSite = site;
                socialSince = now;
            }
            if (now - socialSince < 3 || locating || chaser != null || now < socialRest || LayeredForm.Paused) return;
            if (!Settings.Social)
            {
                if (now < nextSocialLine) return;
                nextSocialLine = now + 300;
                Speak(pets.Find(p => !p.Hidden), Quips.SocialSeen(site, rnd), 3.5);
                return;
            }
            var pet = Helper();
            if (pet == null || pet.Hidden) return;
            locating = true;
            IntPtr hwnd = fg;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                SocialTarget target = null;
                try { target = Social.Locate(hwnd, site); } catch { }
                try { invoker.BeginInvoke(new Action(() => Located(target))); } catch { }
            });
        }

        void Located(SocialTarget target)
        {
            locating = false;
            double now = clock.Elapsed.TotalSeconds;
            if (quitting) return;
            if (target == null || target.Hwnd != socialWindow || target.Site != socialSite || !Settings.Social)
            {
                socialRest = now + 5;
                return;
            }
            var pet = Helper();
            if (pet == null || !pet.CloseSocial(target, CloseSocial))
            {
                socialRest = now + 5;
                return;
            }
            chaser = pet;
            pet.Say(Quips.SocialCaught(target.Site, rnd), 3);
        }

        void CloseSocial(SocialTarget target)
        {
            var pet = chaser;
            socialRest = clock.Elapsed.TotalSeconds + 8;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool closed = false;
                try { closed = Social.Close(target); } catch { }
                try { invoker.BeginInvoke(new Action(() => { if (closed) Speak(pet, Quips.SocialClosed(rnd), 3); })); } catch { }
            });
        }

        void ActivityLine(string text, double chance)
        {
            double now = clock.Elapsed.TotalSeconds;
            var pet = pets.Find(p => !p.Hidden);
            if (pet == null || now < nextActivityLine || rnd.NextDouble() > chance) return;
            nextActivityLine = now + 120;
            Speak(pet, text, 3);
        }

        void CopyChanged(bool copying)
        {
            if (copying)
            {
                ActivityLine(Quips.CopyStart(), 0.3);
                return;
            }
            if (activity.CopySeconds < 2.5 || activity.Progress >= 0 && activity.Progress < 0.85) return;
            var pet = pets.Find(p => !p.Hidden);
            if (pet != null) pet.Cheer();
            ActivityLine(Quips.CopyDone(), 1);
        }

        void WritingChanged(bool writing)
        {
            if (writing) ActivityLine(Quips.Writing(), 0.35);
        }

        void MusicChanged(bool music)
        {
            if (music) ActivityLine(Quips.Music(rnd), 0.4);
        }

        void BatteryChanged(bool low)
        {
            foreach (var p in pets) p.Tired = low;
            Speak(Helper(), low ? Quips.LowBattery(rnd) : Quips.Charging(), 3);
        }

        void HotChanged(bool hot)
        {
            foreach (var p in pets) p.Hot = hot;
            double now = clock.Elapsed.TotalSeconds;
            if (!hot || now < nextHotLine) return;
            nextHotLine = now + 600;
            Speak(Helper(), Quips.Busy(rnd), 3);
        }

        void OnlineChanged(bool online)
        {
            foreach (var p in pets) p.Offline = !online;
            var pet = Helper();
            Speak(pet, online ? Quips.Online() : Quips.Offline(rnd), 3);
            if (online && pet != null) pet.Cheer();
        }

        void Returned()
        {
            var pet = Helper();
            if (pet == null) return;
            pet.Cheer();
            if (Settings.IsBirthday(DateTime.Now) && Settings.CelebratedYear != DateTime.Now.Year) { nextMoment = 0; return; }
            Speak(pet, Quips.Welcome(rnd), 3.5);
        }

        void Moments(double now)
        {
            if (now < nextMoment) return;
            nextMoment = now + 60;
            var day = DateTime.Now;
            var pet = pets.Find(p => p.Free && !p.Hidden);
            if (pet == null) return;
            if (Settings.IsBirthday(day) && Settings.CelebratedYear != day.Year)
            {
                if (!pet.Party(4.5)) return;
                Settings.CelebratedYear = day.Year;
                Settings.Save();
                Speak(pet, Quips.Birthday(), 5);
            }
        }

        void TrackForeground()
        {
            var fg = Native.GetForegroundWindow();
            if (fg == lastForeground) return;
            lastForeground = fg;
            if (fg == IntPtr.Zero || IsOurs(fg) || IsShell(fg)) return;
            lastForeign = fg;
        }

        static bool IsOurs(IntPtr hwnd)
        {
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return pid == (uint)Process.GetCurrentProcess().Id;
        }

        static bool IsShell(IntPtr hwnd)
        {
            var name = new System.Text.StringBuilder(64);
            Native.GetClassName(hwnd, name, name.Capacity);
            string c = name.ToString();
            return c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "NotifyIconOverflowWindow" || c == "Progman" || c == "WorkerW" || c == "TopLevelWindowForOverflowXamlIsland" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow";
        }

        void RestoreFocus()
        {
            if (quitting || lastForeign == IntPtr.Zero || !Native.IsWindow(lastForeign) || Native.IsIconic(lastForeign)) return;
            var fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero && !IsOurs(fg) && !IsShell(fg)) return;
            if (fg != IntPtr.Zero && Control.FromHandle(fg) is DhDialog) return;
            Native.SetForegroundWindow(lastForeign);
        }

        async void CheckUpdates()
        {
            foreach (var app in Apps.All)
            {
                Apps.Detect(app);
                if (!app.IsInstalled) continue;
                var release = await Apps.LatestAsync(app, false);
                if (quitting || release == null || !app.UpdateAvailable) continue;
                string key = app.Name + release.Version;
                if (announced.Contains(key)) continue;
                if (panel.Visible || LayeredForm.Paused) { nextUpdateCheck = Math.Min(nextUpdateCheck, clock.Elapsed.TotalSeconds + 60); return; }
                var pet = pets.Find(p => p.Free) ?? (pets.Count > 0 ? pets[0] : null);
                if (pet == null || pet.Hidden) return;
                announced.Add(key);
                pet.Cheer();
                panel.ShowFor(pet);
                return;
            }
        }

        public void AddPet()
        {
            var pet = new Pet(Sizes[Settings.Size], rnd);
            pet.RightClicked += () => ShowMenu(pet);
            pet.DoubleClicked += () => OpenApps(pet);
            pet.FileDropped += (path, terminal) => Dropped(pet, path, terminal);
            pet.Tired = senses.LowBattery;
            pet.Hot = senses.Hot;
            pet.Offline = senses.Offline;
            pet.FormClosed += (s, e) =>
            {
                pets.Remove(pet);
                if (pets.Count == 0) Quit();
            };
            pets.Add(pet);
            pet.Show();
        }

        void Summoned(Point at)
        {
            if (quitting) return;
            var pet = pets.Find(p => p.Free && !p.Hidden) ?? pets.Find(p => !p.Hidden && !p.Attending);
            if (pet == null)
            {
                if (pets.Count >= 6) return;
                AddPet();
                pet = pets[pets.Count - 1];
            }
            pet.DropFrom(at);
            Speak(pet, Quips.Summoned(rnd), 2.2);
        }

        void OpenApps(Pet pet)
        {
            if (pet == null) pet = pets.Find(p => !p.Hidden);
            if (pet == null) return;
            if (panel.Open && panel.Pet == pet)
            {
                panel.Dismiss();
                return;
            }
            panel.ShowFor(pet);
        }

        void SelfUpdate(string file)
        {
            try
            {
                Process.Start(new ProcessStartInfo(file, "--update") { UseShellExecute = true });
                Quit();
            }
            catch (Exception e)
            {
                MessageBox.Show(Settings.T("Could not update Icarus: ", "Icarus bijwerken lukte niet: ", "Impossible de mettre à jour Icarus : ", "Icarus konnte nicht aktualisiert werden: ") + e.Message, "DHIcarus", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ShowMenu(Pet pet)
        {
            menuTarget = pet;
            Native.SetForegroundWindow(pet.Handle);
            menu.Show(Cursor.Position);
        }

        void BuildMenu()
        {
            var target = menuTarget;
            var old = new ToolStripItem[menu.Items.Count];
            menu.Items.CopyTo(old, 0);
            menu.Items.Clear();
            foreach (var item in old) item.Dispose();
            menu.Restyle();
            menu.AddHeader(string.IsNullOrEmpty(Settings.Name) ? "Icarus" : Settings.T(Settings.Name + "'s Icarus", "Icarus van " + Settings.Name, "Icarus de " + Settings.Name, Settings.Name + "s Icarus"), "v" + Apps.Own);
            menu.Add("DH apps", "apps", () => OpenApps(target ?? (pets.Count > 0 ? pets[0] : null)));
            menu.Add(Settings.T("Write some code", "Iets programmeren", "Écrire du code", "Etwas programmieren"), "code", () =>
            {
                if (target != null) target.StartCode();
                else foreach (var pet in pets.ToArray()) pet.StartCode();
            });
            menu.Add(Settings.T("Another Icarus", "Nog een Icarus", "Un autre Icarus", "Noch ein Icarus"), "plus", AddPet);
            menu.AddSeparator();
            var size = menu.AddSub(Settings.T("Size", "Grootte", "Taille", "Größe"), "size");
            for (int i = 0; i < Sizes.Length; i++)
            {
                int index = i;
                size.DropDownItems.Add(DhMenu.Choice(Settings.T(SizeNames[i][0], SizeNames[i][1], SizeNames[i][2], SizeNames[i][3]), i == Settings.Size, () => SetSize(index)));
            }
            var theme = menu.AddSub(Settings.T("Theme", "Thema", "Thème", "Design"), "sun");
            theme.DropDownItems.Add(DhMenu.Choice(Settings.T("Light", "Licht", "Clair", "Hell"), Settings.Theme == "light", () => SetTheme("light")));
            theme.DropDownItems.Add(DhMenu.Choice(Settings.T("Dark", "Donker", "Sombre", "Dunkel"), Settings.Theme == "dark", () => SetTheme("dark")));
            theme.DropDownItems.Add(DhMenu.Choice(Settings.T("System", "Systeem", "Système", "System"), Settings.Theme == "system", () => SetTheme("system")));
            var language = menu.AddSub(Settings.T("Language", "Taal", "Langue", "Sprache"), "chat");
            language.DropDownItems.Add(DhMenu.Choice("English", Settings.Language == "en", () => SetLanguage("en")));
            language.DropDownItems.Add(DhMenu.Choice("Nederlands", Settings.Language == "nl", () => SetLanguage("nl")));
            language.DropDownItems.Add(DhMenu.Choice("Français", Settings.Language == "fr", () => SetLanguage("fr")));
            language.DropDownItems.Add(DhMenu.Choice("Deutsch", Settings.Language == "de", () => SetLanguage("de")));
            menu.AddSeparator();
            if (target != null)
            {
                if (target.Sleeping) menu.Add(Settings.T("Wake up", "Wakker worden", "Se réveiller", "Aufwachen"), "sun", target.Wake);
                else menu.Add(Settings.T("Go to sleep", "Gaan slapen", "Aller dormir", "Schlafen gehen"), "moon", target.Sleep);
                if (pets.Count > 1) menu.Add(Settings.T("Send this Icarus away", "Deze Icarus wegsturen", "Renvoyer cet Icarus", "Diesen Icarus wegschicken"), "close", target.Close);
            }
            else
            {
                menu.Add(Settings.T("Everyone to sleep", "Iedereen slapen", "Tout le monde au lit", "Alle schlafen"), "moon", () => { foreach (var pet in pets.ToArray()) pet.Sleep(); });
                menu.Add(Settings.T("Everyone wake up", "Iedereen wakker", "Tout le monde debout", "Alle aufwachen"), "sun", () => { foreach (var pet in pets.ToArray()) pet.Wake(); });
            }
            menu.AddSeparator();
            menu.AddSwitch(Settings.T("Talk", "Praten", "Parler", "Sprechen"), "chat", Settings.Talk, () => { Settings.Talk = !Settings.Talk; Settings.Save(); });
            menu.AddSwitch(Settings.T("Close social media", "Sociale media sluiten", "Fermer les réseaux sociaux", "Soziale Medien schließen"), "close", Settings.Social, () => { Settings.Social = !Settings.Social; Settings.Save(); });
            menu.AddSwitch(Settings.T("Climb on windows", "Op vensters klimmen", "Grimper sur les fenêtres", "Auf Fenster klettern"), "climb", Settings.Roam, () => { Settings.Roam = !Settings.Roam; Settings.Save(); });
            bool autostart = Settings.Autostart;
            menu.AddSwitch(Settings.T("Start with Windows", "Starten met Windows", "Démarrer avec Windows", "Mit Windows starten"), "power", autostart, () => Settings.SetAutostart(!autostart));
            menu.AddSeparator();
            menu.AddSwitch(Settings.T("Find other computers", "Andere computers zoeken", "Chercher d'autres ordinateurs", "Andere Computer suchen"), "screens", Settings.Link, ToggleLink);
            if (Settings.Link) menu.Add(Settings.T("Other computers…", "Andere computers…", "Autres ordinateurs…", "Andere Computer…"), "screen", () => LinkWindow.ShowFor(link));
            menu.AddSeparator();
            menu.AddDanger(Settings.T("Quit", "Afsluiten", "Quitter", "Beenden"), "close", Quit);
        }

        void ToggleLink()
        {
            Settings.Link = !Settings.Link;
            Settings.Save();
            if (Settings.Link)
            {
                link.Start();
                LinkWindow.ShowFor(link);
            }
            else
            {
                link.Stop();
                LinkWindow.CloseOpen();
            }
        }

        void WatchTheme()
        {
            if (Settings.ReadSharedTheme() == null) Settings.WriteSharedTheme();
            if (Settings.ReadSharedLanguage() == null) Settings.WriteSharedLanguage();
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreference;
            try
            {
                Directory.CreateDirectory(Settings.SharedFolder);
                themeWatcher = new FileSystemWatcher(Settings.SharedFolder, "*.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                FileSystemEventHandler changed = (s, e) =>
                {
                    string name = e.Name;
                    try { invoker.BeginInvoke(new Action(() => SharedChanged(name))); } catch { }
                };
                themeWatcher.Changed += changed;
                themeWatcher.Created += changed;
                themeWatcher.Renamed += (s, e) => changed(s, e);
                themeWatcher.EnableRaisingEvents = true;
            }
            catch { }
        }

        void OnUserPreference(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (Settings.Theme != "system") return;
            try { invoker.BeginInvoke(new Action(Theme.Apply)); } catch { }
        }

        void SharedThemeChanged()
        {
            string shared = Settings.ReadSharedTheme();
            if (quitting || shared == null || shared == Settings.Theme) return;
            Settings.Theme = shared;
            Settings.Save();
            Theme.Apply();
        }

        void SetTheme(string theme)
        {
            Settings.Theme = theme;
            Settings.Save();
            Settings.WriteSharedTheme();
            Theme.Apply();
        }

        void SharedLanguageChanged()
        {
            string shared = Settings.ReadSharedLanguage();
            if (quitting || shared == null || shared == Settings.Language) return;
            Settings.Language = shared;
            Settings.Save();
        }

        void SetLanguage(string language)
        {
            Settings.Language = language;
            Settings.Save();
            Settings.WriteSharedLanguage();
        }

        void SetSize(int index)
        {
            Settings.Size = index;
            Settings.Save();
            foreach (var pet in pets) pet.ApplySize(Sizes[index]);
        }

        void Quit()
        {
            if (quitting) return;
            quitting = true;
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            panel.Close();
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreference;
            if (themeWatcher != null) themeWatcher.Dispose();
            senses.Dispose();
            activity.Dispose();
            summon.Dispose();
            LinkWindow.CloseOpen();
            link.Dispose();
            Share.RestoreCursor();
            foreach (var pet in pets.ToArray()) pet.Close();
            quitSignal.Dispose();
            ExitThread();
        }
    }
}