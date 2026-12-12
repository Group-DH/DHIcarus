/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DHIcarus
{
    sealed class Activity : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMeter
        {
            [PreserveSig] int GetPeakValue(out float peak);
        }

        static readonly Regex Percent = new Regex(@"(\d{1,3})\s*%");
        static readonly Regex Compose = new Regex(@"^(Untitled|Naamloos|Sans titre|Unbenannt)\s+-\s+(Message|Bericht|Nachricht)\b|^(Write|Opstellen|Rédaction|Verfassen)\s*:", RegexOptions.IgnoreCase);

        public event Action<bool> CopyChanged, WritingChanged, MusicChanged;

        public bool Copying { get; private set; }
        public float Progress { get; private set; }
        public bool Writing { get; private set; }
        public bool Music { get; private set; }
        public double CopySeconds { get { return t - copySince; } }

        readonly HashSet<IntPtr> drafts = new HashSet<IntPtr>();
        double t, nextCopy, nextWrite, nextSound, nextDevice, copySince, loudFor, quietFor;
        IDeviceEnumerator devices;
        IDevice device;
        IMeter meter;

        public Activity()
        {
            Progress = -1;
        }

        public void Step(double dt)
        {
            t += dt;
            if (t >= nextCopy)
            {
                nextCopy = t + 0.4;
                CheckCopy();
            }
            if (t >= nextWrite)
            {
                nextWrite = t + 0.5;
                CheckWriting();
            }
            if (t >= nextSound)
            {
                nextSound = t + 0.2;
                CheckSound(0.2);
            }
        }

        static string Title(IntPtr hwnd)
        {
            var text = new StringBuilder(256);
            Native.GetWindowText(hwnd, text, text.Capacity);
            return text.ToString();
        }

        void CheckCopy()
        {
            IntPtr found = IntPtr.Zero, w = IntPtr.Zero;
            while ((w = Native.FindWindowEx(IntPtr.Zero, w, "OperationStatusWindow", null)) != IntPtr.Zero)
                if (Native.IsWindowVisible(w)) { found = w; break; }
            float progress = -1;
            if (found != IntPtr.Zero)
            {
                var m = Percent.Match(Title(found));
                if (m.Success) progress = Math.Min(100, int.Parse(m.Groups[1].Value)) / 100f;
            }
            var files = GroupStatus.Files();
            double age = files == null ? 99 : (DateTime.UtcNow - files.Updated).TotalSeconds;
            bool dhfile = files != null && files.Busy && age > -5 && age < 8 && Runs(files.Pid, "DHFile");
            if (progress < 0 && dhfile) progress = files.Progress;
            bool copying = found != IntPtr.Zero || dhfile;
            if (copying) Progress = progress;
            if (copying == Copying) return;
            Copying = copying;
            if (copying) copySince = t;
            if (CopyChanged != null) CopyChanged(copying);
        }

        static bool Runs(int pid, string name)
        {
            if (pid <= 0) return false;
            try
            {
                using (var process = Process.GetProcessById(pid)) return string.Equals(process.ProcessName, name, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        void CheckWriting()
        {
            drafts.RemoveWhere(h => !Native.IsWindow(h));
            var fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero && !drafts.Contains(fg) && Compose.IsMatch(Title(fg))) drafts.Add(fg);
            bool writing = fg != IntPtr.Zero && drafts.Contains(fg);
            if (!writing && fg != IntPtr.Zero)
            {
                var mail = GroupStatus.Compose();
                uint pid;
                Native.GetWindowThreadProcessId(fg, out pid);
                writing = mail != null && mail.Composing && mail.Pid > 0 && pid == (uint)mail.Pid && Runs(mail.Pid, "DHMail");
            }
            if (writing == Writing) return;
            Writing = writing;
            if (WritingChanged != null) WritingChanged(writing);
        }

        void CheckSound(double step)
        {
            try
            {
                if (meter == null || t >= nextDevice)
                {
                    nextDevice = t + 15;
                    Connect();
                }
                float peak;
                if (meter == null || meter.GetPeakValue(out peak) != 0)
                {
                    Release();
                    peak = 0;
                }
                if (peak > 0.02f)
                {
                    loudFor += step;
                    quietFor = 0;
                }
                else
                {
                    quietFor += step;
                    if (quietFor > 1.5 && !Music) loudFor = 0;
                }
                bool music = Music ? quietFor < 6 : loudFor >= 5;
                if (music == Music) return;
                Music = music;
                if (!music) loudFor = 0;
                if (MusicChanged != null) MusicChanged(music);
            }
            catch
            {
                Release();
            }
        }

        void Connect()
        {
            Release();
            if (devices == null) devices = (IDeviceEnumerator)new DeviceEnumerator();
            IDevice found;
            if (devices.GetDefaultAudioEndpoint(0, 1, out found) != 0 || found == null) return;
            device = found;
            var iid = typeof(IMeter).GUID;
            object result;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out result) == 0) meter = result as IMeter;
        }

        void Release()
        {
            if (meter != null) Marshal.ReleaseComObject(meter);
            if (device != null) Marshal.ReleaseComObject(device);
            meter = null;
            device = null;
        }

        public void Dispose()
        {
            Release();
            if (devices != null) Marshal.ReleaseComObject(devices);
            devices = null;
        }
    }
}