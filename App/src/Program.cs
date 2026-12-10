/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace DHIcarus
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Contains("--guard"))
            {
                Taskbar.RunGuard(args);
                return;
            }
            try { Native.SetProcessDPIAware(); } catch { }
            using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) Theme.Dpi = g.DpiX / 96f;
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool updated = args.Contains("--updated");
            var drop = Summon.Parse(args);
            if (args.Contains("--uninstall"))
            {
                Installer.Uninstall(args.Contains("--quiet"));
                return;
            }
            if (args.Contains("--update"))
            {
                try
                {
                    Installer.Update();
                    Process.Start(Installer.Exe, "--updated");
                }
                catch (Exception e)
                {
                    MessageBox.Show("Could not update Icarus: " + e.Message, "DHIcarus", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }
            if (Installer.IsSetupFile || args.Contains("--setup"))
            {
                Settings.Theme = Settings.ReadSharedTheme() ?? "light";
                Theme.Apply();
                using (var setup = new SetupForm())
                {
                    Application.Run(setup);
                    if (setup.Done) Process.Start(Installer.Exe, "--installed" + (drop.HasValue ? " --drop " + drop.Value.X + " " + drop.Value.Y : ""));
                }
                return;
            }

            using (var mutex = new Mutex(false, Installer.MutexName))
            {
                bool owned;
                try { owned = mutex.WaitOne(updated ? 15000 : 0); }
                catch (AbandonedMutexException) { owned = true; }
                if (!owned)
                {
                    if (drop.HasValue) Summon.Send(drop.Value);
                    return;
                }
                Settings.Load();
                Theme.Apply();
                Application.Run(new PetContext(updated, args.Contains("--installed"), drop));
                mutex.ReleaseMutex();
            }
        }
    }
}