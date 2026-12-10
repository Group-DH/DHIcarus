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

        public static void Install(string name, string birthday, bool autostart, bool desktop, bool dock)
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
                Settings.Birthday = birthday ?? "";
                Settings.Dock = dock;
                Settings.Save();
            }
            Settings.SetAutostart(autostart, Exe);
        }

        public static void Update()
        {
            bool autostart = Settings.Autostart;
            WaitForExit(15000);
            Install(null, null, autostart, HasDesktopShortcut, Settings.Dock);
        }

        public static void Uninstall(bool quiet)
        {
            if (!quiet && MessageBox.Show("Do you want to remove DHIcarus? Icarus will miss you.", "DHIcarus", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            StopRunning();
            Taskbar.Restore();
            Settings.SetAutostart(false);
            TryDelete(StartMenu);
            TryDelete(Desktop);
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(Settings.Key, false); } catch { }
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Dir + "\"")
            {
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            });
            if (!quiet) MessageBox.Show("DHIcarus has been removed. Goodbye!", "DHIcarus", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "Icarus, the Group DH assistant" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            catch { }
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    sealed class SetupForm : DhDialog
    {
        readonly DhInput name = new DhInput();
        readonly DhDatePicker birthday = new DhDatePicker();
        readonly DhSwitch autostart, desktop, dock;
        readonly DhButton install, cancel;
        readonly Label error;
        readonly Image logo;
        public bool Done;

        public SetupForm()
        {
            bool update = Installer.Installed;
            Settings.Load();
            Text = update ? "Update DHIcarus" : "Install DHIcarus";
            StartPosition = FormStartPosition.CenterScreen;
            int pad = Theme.S(26), width = Theme.S(460), inner = width - pad * 2;
            try { logo = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("apps.DHIcarus.png")); } catch { }

            var title = MakeLabel(update ? "Update Icarus" : "Welcome to Icarus", Theme.UiFont(21, FontStyle.Bold), Theme.Title);
            title.SetBounds(pad + Theme.S(74), Theme.S(30), inner - Theme.S(74), Theme.S(30));
            var by = MakeLabel("The Group DH assistant  ·  v" + Apps.Own, Theme.UiFont(13.5f), Theme.Muted);
            by.SetBounds(pad + Theme.S(74), Theme.S(62), inner - Theme.S(74), Theme.S(20));

            var ask = MakeLabel("What should Icarus call you?", Theme.SemiboldFont(14), Theme.Text);
            ask.SetBounds(pad, Theme.S(112), inner, Theme.S(22));
            name.SetBounds(pad, Theme.S(138), inner, Theme.S(38));
            name.Box.Text = Settings.Name;
            name.Box.MaxLength = 32;
            name.Box.AccessibleName = "Your name";
            name.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } };
            var askBirthday = MakeLabel("Your birthday (optional)", Theme.SemiboldFont(14), Theme.Text);
            askBirthday.SetBounds(pad, Theme.S(190), inner, Theme.S(22));
            birthday.SetBounds(pad, Theme.S(216), Theme.S(200), Theme.S(38));
            birthday.Value = Settings.BirthdayDate;
            birthday.AccessibleName = "Your birthday";
            birthday.Placeholder = "Pick your birthday";
            var hint = MakeLabel("Icarus will celebrate with you", Theme.UiFont(12.5f), Theme.Muted);
            hint.SetBounds(pad + Theme.S(212), Theme.S(226), inner - Theme.S(212), Theme.S(20));
            error = MakeLabel("", Theme.UiFont(12.5f), Theme.Danger);
            error.SetBounds(pad, Theme.S(258), inner, Theme.S(20));

            autostart = new DhSwitch("Start when Windows starts", !update || Settings.Autostart);
            autostart.SetBounds(pad, Theme.S(282), inner, Theme.S(34));
            desktop = new DhSwitch("Shortcut on the desktop", !update || Installer.HasDesktopShortcut);
            desktop.SetBounds(pad, Theme.S(318), inner, Theme.S(34));
            dock = new DhSwitch("DH dock instead of the Windows taskbar", !update || Settings.Dock);
            dock.SetBounds(pad, Theme.S(354), inner, Theme.S(34));

            install = new DhButton(update ? "Update" : "Install", true);
            install.Width = Math.Max(Theme.S(120), install.PreferredWidth());
            cancel = new DhButton("Cancel", false);
            cancel.Width = Math.Max(Theme.S(110), cancel.PreferredWidth());
            int by2 = Theme.S(412);
            install.Location = new Point(width - pad - install.Width, by2);
            cancel.Location = new Point(install.Left - Theme.S(10) - cancel.Width, by2);
            install.Click += (s, e) => Go();
            cancel.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { title, by, ask, name, askBirthday, birthday, hint, error, autostart, desktop, dock, cancel, install });
            ClientSize = new Size(width, by2 + install.Height + pad);
            AddTitleBar();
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
            e.Graphics.DrawImage(logo, Theme.S(26), TitleHeight + Theme.S(28), Theme.S(60), Theme.S(60));
        }

        void Go()
        {
            string value = name.Box.Text.Trim();
            if (value.Length == 0)
            {
                error.Text = "Fill in your name, so Icarus knows who you are.";
                name.Box.Focus();
                return;
            }
            string day = birthday.Value.HasValue ? birthday.Value.Value.ToString("dd-MM") : "";
            install.Enabled = cancel.Enabled = false;
            install.Text = "Installing…";
            Cursor = DhCursors.Wait;
            try
            {
                Installer.Install(value, day, autostart.On, desktop.On, dock.On);
                Done = true;
                Close();
            }
            catch (Exception ex)
            {
                Cursor = DhCursors.Auto;
                install.Enabled = cancel.Enabled = true;
                install.Text = "Try again";
                error.Text = "Could not install: " + ex.Message;
            }
        }
    }
}