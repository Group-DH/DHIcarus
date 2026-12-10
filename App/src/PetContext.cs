/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    sealed class PetContext : ApplicationContext
    {
        static readonly float[] Sizes = { 0.25f, 0.35f, 0.5f };
        static readonly string[] SizeNames = { "Klein", "Normaal", "Groot" };
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string SettingsKey = @"Software\Group DH\DHIcarus";
        const string RunName = "DHIcarus";

        readonly List<Pet> pets = new List<Pet>();
        readonly Random rnd = new Random();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon tray;
        double last, housekeeping;
        int sizeIndex;
        bool quitting;
        Pet menuTarget;

        public PetContext()
        {
            sizeIndex = LoadSize();
            var icon = new Icon(Icon.ExtractAssociatedIcon(Application.ExecutablePath), SystemInformation.SmallIconSize);
            menu.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
            menu.Closed += (s, e) => menuTarget = null;
            tray = new NotifyIcon { Icon = icon, Text = "DHIcarus", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) foreach (var pet in pets.ToArray()) pet.Cheer();
            };
            AddPet();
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
            foreach (var pet in pets.ToArray()) pet.Step(dt, check, fullscreen);
        }

        static bool FullscreenAppOpen()
        {
            int state;
            if (Native.SHQueryUserNotificationState(out state) != 0) return false;
            return state == 2 || state == 3 || state == 4;
        }

        public void AddPet()
        {
            var pet = new Pet(Sizes[sizeIndex], rnd);
            pet.RightClicked += () => ShowMenu(pet);
            pet.FormClosed += (s, e) =>
            {
                pets.Remove(pet);
                if (pets.Count == 0) Quit();
            };
            pets.Add(pet);
            pet.Show();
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
            menu.Items.Clear();
            menu.Items.Add("Nog een Icarus", null, (s, e) => AddPet());
            var size = new ToolStripMenuItem("Grootte");
            for (int i = 0; i < Sizes.Length; i++)
            {
                int index = i;
                size.DropDownItems.Add(new ToolStripMenuItem(SizeNames[i], null, (s, e) => SetSize(index)) { Checked = i == sizeIndex });
            }
            menu.Items.Add(size);
            if (target != null)
            {
                menu.Items.Add(target.Sleeping ? "Wakker worden" : "Gaan slapen", null, (s, e) => target.ToggleSleep());
                if (pets.Count > 1) menu.Items.Add("Deze Icarus wegsturen", null, (s, e) => target.Close());
            }
            else
            {
                menu.Items.Add("Iedereen slapen", null, (s, e) => { foreach (var pet in pets.ToArray()) pet.Sleep(); });
                menu.Items.Add("Iedereen wakker", null, (s, e) => { foreach (var pet in pets.ToArray()) pet.Wake(); });
            }
            bool autostart = Autostart();
            menu.Items.Add(new ToolStripMenuItem("Starten met Windows", null, (s, e) => SetAutostart(!autostart)) { Checked = autostart });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Afsluiten", null, (s, e) => Quit());
        }

        static int LoadSize()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
            {
                object value = key == null ? null : key.GetValue("Size");
                return value is int ? Math.Max(0, Math.Min(Sizes.Length - 1, (int)value)) : 1;
            }
        }

        void SetSize(int index)
        {
            sizeIndex = index;
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey)) key.SetValue("Size", index, RegistryValueKind.DWord);
            foreach (var pet in pets) pet.ApplySize(Sizes[index]);
        }

        static bool Autostart()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && key.GetValue(RunName) != null;
        }

        static void SetAutostart(bool on)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                else key.DeleteValue(RunName, false);
            }
        }

        void Quit()
        {
            if (quitting) return;
            quitting = true;
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            foreach (var pet in pets.ToArray()) pet.Close();
            ExitThread();
        }
    }
}