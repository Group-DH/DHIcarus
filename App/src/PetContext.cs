/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class PetContext : ApplicationContext
    {
        static readonly float[] Sizes = { 0.25f, 0.35f, 0.5f };
        static readonly string[] SizeNames = { "Klein", "Normaal", "Groot" };

        sealed class Talk
        {
            public Pet A, B;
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
        readonly HashSet<string> announced = new HashSet<string>();
        List<Ledge> ledges = new List<Ledge>();
        double last, housekeeping, scan, nextTalk, nextUpdateCheck, greetAt;
        string greeting;
        bool quitting;
        Pet menuTarget;
        Launcher launcher;
        Talk talk;

        public PetContext(bool updated, bool installed)
        {
            invoker.CreateControl();
            var icon = new Icon(Icon.ExtractAssociatedIcon(Application.ExecutablePath), SystemInformation.SmallIconSize);
            menu.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
            menu.Closed += (s, e) => menuTarget = null;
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

            AddPet();
            greeting = updated ? "Ik ben bijgewerkt naar v" + Apps.Own + "!"
                : installed ? Lines.Greeting() + " Dubbelklik op mij voor de DH apps."
                : Lines.Greeting();
            greetAt = 2.5;
            nextTalk = 50 + rnd.NextDouble() * 60;
            nextUpdateCheck = 30;
            timer.Interval = 15;
            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, now - last);
            last = now;
            if (dt <= 0) return;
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
            foreach (var pet in pets.ToArray()) pet.Step(dt, check, fullscreen, ledges);

            if (greeting != null && now >= greetAt)
            {
                if (Settings.Talk && pets.Count > 0) pets[0].Say(greeting, 4.5);
                greeting = null;
            }
            Conversations(now);
            if (now >= nextUpdateCheck)
            {
                nextUpdateCheck = now + 6 * 3600;
                CheckUpdates();
            }
        }

        static bool FullscreenAppOpen()
        {
            int state;
            if (Native.SHQueryUserNotificationState(out state) != 0) return false;
            return state == 2 || state == 3 || state == 4;
        }

        // Now and then two Icarus on the same floor walk up to each other and chat in code.
        void Conversations(double now)
        {
            if (talk == null)
            {
                if (now < nextTalk || pets.Count < 2) return;
                nextTalk = now + 40 + rnd.NextDouble() * 80;
                if (!Settings.Talk) return;
                var free = pets.FindAll(p => p.Free);
                for (int i = 0; i < free.Count; i++)
                    for (int j = i + 1; j < free.Count; j++)
                    {
                        Pet a = free[i], b = free[j];
                        if (a.Surface != b.Surface || Math.Abs(a.FootY - b.FootY) > 4) continue;
                        if (!Screen.FromPoint(new Point((int)a.Cx, (int)a.FootY - 4)).Equals(Screen.FromPoint(new Point((int)b.Cx, (int)b.FootY - 4)))) continue;
                        if (Math.Abs(a.Cx - b.Cx) > 1400 * Theme.Dpi) continue;
                        talk = new Talk { A = a, B = b, Lines = Lines.Talks[rnd.Next(Lines.Talks.Length)] };
                        a.Meet(b);
                        b.Meet(a);
                        return;
                    }
                return;
            }
            Pet x = talk.A, y = talk.B;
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
                talk = null;
            }
        }

        // Tells you once when one of your DH apps has a new version on GitHub.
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
                announced.Add(key);
                var pet = pets.Find(p => p.Free) ?? (pets.Count > 0 ? pets[0] : null);
                if (pet != null) pet.Say("Er is een update voor " + app.Name + " (v" + release.Version + ")! Dubbelklik op mij.", 6);
                return;
            }
        }

        public void AddPet()
        {
            var pet = new Pet(Sizes[Settings.Size], rnd);
            pet.RightClicked += () => ShowMenu(pet);
            pet.DoubleClicked += () => OpenApps(pet);
            pet.FormClosed += (s, e) =>
            {
                pets.Remove(pet);
                if (pets.Count == 0) Quit();
            };
            pets.Add(pet);
            pet.Show();
        }

        void OpenApps(Pet pet)
        {
            if (launcher != null && !launcher.IsDisposed)
            {
                if (launcher.WindowState == FormWindowState.Minimized) launcher.WindowState = FormWindowState.Normal;
                launcher.Activate();
                return;
            }
            launcher = new Launcher(text =>
            {
                var speaker = pet != null && !pet.IsDisposed ? pet : pets.Count > 0 ? pets[0] : null;
                if (speaker != null && Settings.Talk) speaker.Say(text, 3);
            }, SelfUpdate);
            launcher.FormClosed += (s, e) => launcher = null;
            launcher.PlaceNear(pet != null ? new Point((int)pet.Cx, (int)pet.FootY - Theme.S(60)) : Cursor.Position);
            launcher.Show();
            launcher.Activate();
            if (pet != null)
            {
                pet.Cheer();
                if (Settings.Talk) pet.Say("Hier zijn alle DH apps!", 2.5);
            }
        }

        // Runs the downloaded setup in update mode; it waits for this Icarus to close.
        void SelfUpdate(string file)
        {
            try
            {
                Process.Start(new ProcessStartInfo(file, "--update") { UseShellExecute = true });
                Quit();
            }
            catch (Exception e)
            {
                MessageBox.Show("Icarus bijwerken lukte niet: " + e.Message, "DHIcarus", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            foreach (ToolStripItem item in menu.Items) item.Dispose();
            menu.Items.Clear();
            menu.AddHeader(string.IsNullOrEmpty(Settings.Name) ? "Icarus" : "Icarus van " + Settings.Name, "v" + Apps.Own);
            menu.Add("DH apps", "apps", () => OpenApps(target ?? (pets.Count > 0 ? pets[0] : null)));
            menu.Add("Iets programmeren", "code", () =>
            {
                if (target != null) target.StartCode();
                else foreach (var pet in pets.ToArray()) pet.StartCode();
            });
            menu.Add("Nog een Icarus", "plus", AddPet);
            menu.AddSeparator();
            var size = menu.AddSub("Grootte", "size");
            for (int i = 0; i < Sizes.Length; i++)
            {
                int index = i;
                size.DropDownItems.Add(DhMenu.Choice(SizeNames[i], i == Settings.Size, () => SetSize(index)));
            }
            if (target != null)
            {
                if (target.Sleeping) menu.Add("Wakker worden", "sun", target.Wake);
                else menu.Add("Gaan slapen", "moon", target.Sleep);
                if (pets.Count > 1) menu.Add("Deze Icarus wegsturen", "close", target.Close);
            }
            else
            {
                menu.Add("Iedereen slapen", "moon", () => { foreach (var pet in pets.ToArray()) pet.Sleep(); });
                menu.Add("Iedereen wakker", "sun", () => { foreach (var pet in pets.ToArray()) pet.Wake(); });
            }
            menu.AddSeparator();
            menu.AddSwitch("Praten", "chat", Settings.Talk, () => { Settings.Talk = !Settings.Talk; Settings.Save(); });
            menu.AddSwitch("Op vensters klimmen", "climb", Settings.Roam, () => { Settings.Roam = !Settings.Roam; Settings.Save(); });
            bool autostart = Settings.Autostart;
            menu.AddSwitch("Starten met Windows", "power", autostart, () => Settings.SetAutostart(!autostart));
            menu.AddSeparator();
            menu.AddDanger("Afsluiten", "close", Quit);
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
            if (launcher != null && !launcher.IsDisposed) launcher.Close();
            foreach (var pet in pets.ToArray()) pet.Close();
            quitSignal.Dispose();
            ExitThread();
        }
    }
}