/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    // Installs DHIcarus for the current user, like the other DH apps: no admin rights needed.
    static class Installer
    {
        public const string MutexName = "GroupDH.DHIcarus";
        public const string QuitName = "GroupDH.DHIcarus.Quit";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DHIcarus";

        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "dhicarus");
        public static readonly string Exe = Path.Combine(Dir, "DHIcarus.exe");
        static readonly string StartMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DHIcarus.lnk");
        static readonly string Desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "DHIcarus.lnk");

        public static bool IsSetupFile
        {
            get { return Path.GetFileNameWithoutExtension(Application.ExecutablePath).IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        public static bool Installed { get { return File.Exists(Exe); } }
        public static bool HasDesktopShortcut { get { return File.Exists(Desktop); } }

        // Asks a running Icarus to close, and waits for it; an older one that does not listen is ended.
        public static void StopRunning()
        {
            try
            {
                EventWaitHandle quit;
                if (EventWaitHandle.TryOpenExisting(QuitName, out quit)) using (quit) quit.Set();
            }
            catch { }
            if (!WaitForExit(6000))
            {
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id != me && p.ProcessName.StartsWith("DHIcarus", StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(3000); }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
        }

        // True once no Icarus holds the single-instance mutex any more.
        public static bool WaitForExit(int ms)
        {
            Mutex mutex;
            if (!Mutex.TryOpenExisting(MutexName, out mutex)) return true;
            using (mutex)
            {
                bool owned;
                try { owned = mutex.WaitOne(ms); }
                catch (AbandonedMutexException) { owned = true; }
                if (owned) mutex.ReleaseMutex();
                return owned;
            }
        }

        public static void Install(string name, bool autostart, bool desktop)
        {
            StopRunning();
            Directory.CreateDirectory(Dir);
            string self = Application.ExecutablePath;
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; ; i++)
                {
                    try { File.Copy(self, Exe, true); break; }
                    catch (IOException) { if (i >= 20) throw; Thread.Sleep(300); }
                }
            }
            using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", "DHIcarus");
                key.SetValue("DisplayVersion", Apps.Own.ToString());
                key.SetValue("Publisher", "Group DH");
                key.SetValue("DisplayIcon", Exe + ",0");
                key.SetValue("InstallLocation", Dir);
                key.SetValue("URLInfoAbout", "https://group-dh.com");
                key.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                key.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall --quiet");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
            }
            Shortcut(StartMenu);
            if (desktop) Shortcut(Desktop);
            else TryDelete(Desktop);
            if (name != null)
            {
                Settings.Load();
                Settings.Name = name.Trim();
                Settings.Save();
            }
            Settings.SetAutostart(autostart, Exe);
        }

        // A silent update, started by Icarus himself after downloading a new version.
        public static void Update()
        {
            bool autostart = Settings.Autostart;
            WaitForExit(15000);
            Install(null, autostart, HasDesktopShortcut);
        }

        public static void Uninstall(bool quiet)
        {
            if (!quiet && MessageBox.Show("Wil je DHIcarus verwijderen? Icarus zal je missen.", "DHIcarus", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            StopRunning();
            Settings.SetAutostart(false);
            TryDelete(StartMenu);
            TryDelete(Desktop);
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(Settings.Key, false); } catch { }
            // The running exe cannot delete itself: let cmd remove the folder once this process is gone.
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Dir + "\"")
            {
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            });
            if (!quiet) MessageBox.Show("DHIcarus is verwijderd. Tot ziens!", "DHIcarus", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static void Shortcut(string path)
        {
            try
            {
                var type = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(type);
                object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                var lt = link.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Exe });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Dir });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { Exe + ",0" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "Icarus, de assistent van Group DH" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            catch { }
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    // The setup window: who you are, start with Windows, desktop shortcut.
    sealed class SetupForm : DhDialog
    {
        readonly DhInput name = new DhInput();
        readonly DhSwitch autostart, desktop;
        readonly DhButton install, cancel;
        readonly Label error;
        readonly Image logo;
        public bool Done;

        public SetupForm()
        {
            bool update = Installer.Installed;
            Settings.Load();
            Text = update ? "DHIcarus bijwerken" : "DHIcarus installeren";
            StartPosition = FormStartPosition.CenterScreen;
            int pad = Theme.S(26), width = Theme.S(460), inner = width - pad * 2;
            try { logo = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("apps.DHIcarus.png")); } catch { }

            var title = MakeLabel(update ? "Icarus bijwerken" : "Welkom bij Icarus", Theme.UiFont(21, FontStyle.Bold), Theme.Title);
            title.SetBounds(pad + Theme.S(74), Theme.S(30), inner - Theme.S(74), Theme.S(30));
            var by = MakeLabel("De assistent van Group DH  ·  v" + Apps.Own, Theme.UiFont(13.5f), Theme.Muted);
            by.SetBounds(pad + Theme.S(74), Theme.S(62), inner - Theme.S(74), Theme.S(20));
            var intro = MakeLabel("Icarus wandelt over je bureaublad, klimt op je vensters, schrijft af en toe een stukje code en houdt je DH apps up-to-date.", Theme.UiFont(14), Theme.Text);
            intro.SetBounds(pad, Theme.S(108), inner, Theme.S(44));

            var ask = MakeLabel("Hoe mag Icarus je noemen?", Theme.SemiboldFont(14), Theme.Text);
            ask.SetBounds(pad, Theme.S(166), inner, Theme.S(22));
            name.SetBounds(pad, Theme.S(192), inner, Theme.S(38));
            name.Box.Text = Settings.Name;
            name.Box.MaxLength = 32;
            name.Box.AccessibleName = "Je naam";
            name.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } };
            error = MakeLabel("", Theme.UiFont(12.5f), Theme.Danger);
            error.SetBounds(pad, Theme.S(232), inner, Theme.S(20));

            autostart = new DhSwitch("Starten wanneer Windows opstart", !update || Settings.Autostart);
            autostart.SetBounds(pad, Theme.S(256), inner, Theme.S(34));
            desktop = new DhSwitch("Snelkoppeling op het bureaublad", !update || Installer.HasDesktopShortcut);
            desktop.SetBounds(pad, Theme.S(292), inner, Theme.S(34));

            install = new DhButton(update ? "Bijwerken" : "Installeren", true);
            install.Width = Math.Max(Theme.S(120), install.PreferredWidth());
            cancel = new DhButton("Annuleren", false);
            cancel.Width = Math.Max(Theme.S(110), cancel.PreferredWidth());
            int by2 = Theme.S(350);
            install.Location = new Point(width - pad - install.Width, by2);
            cancel.Location = new Point(install.Left - Theme.S(10) - cancel.Width, by2);
            install.Click += (s, e) => Go();
            cancel.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { title, by, intro, ask, name, error, autostart, desktop, cancel, install });
            ClientSize = new Size(width, by2 + install.Height + pad);
            AcceptButton = null;
            KeyPreview = true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            name.Box.Focus();
            name.Box.SelectAll();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (logo == null) return;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(logo, Theme.S(26), Theme.S(28), Theme.S(60), Theme.S(60));
        }

        void Go()
        {
            string value = name.Box.Text.Trim();
            if (value.Length == 0)
            {
                error.Text = "Vul je naam in, dan weet Icarus wie je bent.";
                name.Box.Focus();
                return;
            }
            install.Enabled = cancel.Enabled = false;
            install.Text = "Bezig…";
            Cursor = Cursors.WaitCursor;
            try
            {
                Installer.Install(value, autostart.On, desktop.On);
                Done = true;
                Close();
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                install.Enabled = cancel.Enabled = true;
                install.Text = "Opnieuw proberen";
                error.Text = "Installeren lukte niet: " + ex.Message;
            }
        }
    }
}