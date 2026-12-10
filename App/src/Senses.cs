/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    sealed class Senses : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize, dwTime; }

        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        public event Action<string> Copied;
        public event Action<bool> BatteryChanged, HotChanged, OnlineChanged;
        public event Action Returned;

        public bool LowBattery { get; private set; }
        public bool Hot { get; private set; }
        public bool Offline { get; private set; }

        readonly SynchronizationContext ui;
        double t, nextBattery, nextCpu = 2, nextNetwork = 3, hotFor, coolFor, lastReturn = -999;
        long lastIdle, lastTotal;
        int offlineChecks;
        bool away;

        public Senses()
        {
            ui = SynchronizationContext.Current;
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
            AddClipboardFormatListener(Handle);
            SystemEvents.SessionSwitch += OnSessionSwitch;
            long idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user)) { lastIdle = idle; lastTotal = kernel + user; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x031D && Copied != null)
            {
                string text = null;
                try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch { }
                if (!string.IsNullOrEmpty(text)) Copied(text);
            }
            base.WndProc(ref m);
        }

        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason != SessionSwitchReason.SessionUnlock && e.Reason != SessionSwitchReason.SessionLogon) return;
            if (ui != null) ui.Post(_ => Return(), null);
        }

        void Return()
        {
            away = false;
            if (t - lastReturn < 60) return;
            lastReturn = t;
            if (Returned != null) Returned();
        }

        public void Step(double dt)
        {
            t += dt;
            var input = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            if (GetLastInputInfo(ref input))
            {
                uint idleMs = (uint)Environment.TickCount - input.dwTime;
                if (idleMs > 10 * 60 * 1000) away = true;
                else if (away && idleMs < 3000) Return();
            }
            if (t >= nextBattery)
            {
                nextBattery = t + 15;
                var power = SystemInformation.PowerStatus;
                bool battery = (power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && power.BatteryLifePercent <= 1;
                bool low = battery && power.PowerLineStatus == PowerLineStatus.Offline && power.BatteryLifePercent <= (LowBattery ? 0.2f : 0.15f);
                if (low != LowBattery)
                {
                    LowBattery = low;
                    if (BatteryChanged != null) BatteryChanged(low);
                }
            }
            if (t >= nextCpu)
            {
                double step = 2;
                nextCpu = t + step;
                long idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    long dIdle = idle - lastIdle, dTotal = kernel + user - lastTotal;
                    lastIdle = idle;
                    lastTotal = kernel + user;
                    double load = dTotal > 0 ? 1 - (double)dIdle / dTotal : 0;
                    if (load > 0.85) { hotFor += step; coolFor = 0; }
                    else if (load < 0.6) { coolFor += step; hotFor = 0; }
                    bool hot = Hot ? coolFor < 8 : hotFor >= 12;
                    if (hot != Hot)
                    {
                        Hot = hot;
                        if (HotChanged != null) HotChanged(hot);
                    }
                }
            }
            if (t >= nextNetwork)
            {
                nextNetwork = t + 5;
                bool available;
                try { available = NetworkInterface.GetIsNetworkAvailable(); } catch { available = true; }
                offlineChecks = available ? 0 : offlineChecks + 1;
                bool offline = offlineChecks >= 2;
                if (offline != Offline && (offline || available))
                {
                    Offline = offline;
                    if (OnlineChanged != null) OnlineChanged(!offline);
                }
            }
        }

        public void Dispose()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            if (Handle != IntPtr.Zero)
            {
                RemoveClipboardFormatListener(Handle);
                DestroyHandle();
            }
        }
    }
}