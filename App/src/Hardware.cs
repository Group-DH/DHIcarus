/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    enum NetKind { Offline, Wifi, Wired }

    static class Hardware
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
            [PreserveSig] int GetMasterVolumeLevel(out float level);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        const string NightKey = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";

        const string RadioScript =
            "$ProgressPreference = 'SilentlyContinue'\n" +
            "Add-Type -AssemblyName System.Runtime.WindowsRuntime\n" +
            "$m = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1\n" +
            "function Wait-Op($op, [Type]$t) { $task = $m.MakeGenericMethod($t).Invoke($null, @($op)); $null = $task.Wait(10000); $task.Result }\n" +
            "$null = [Windows.Devices.Radios.Radio, Windows.System.Devices, ContentType = WindowsRuntime]\n" +
            "$null = Wait-Op ([Windows.Devices.Radios.Radio]::RequestAccessAsync()) ([Windows.Devices.Radios.RadioAccessStatus])\n" +
            "$list = [System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]]\n" +
            "$radios = Wait-Op ([Windows.Devices.Radios.Radio]::GetRadiosAsync()) ($list)\n" +
            "if ($kind) { foreach ($r in $radios) { if (\"$($r.Kind)\" -eq $kind) { $null = Wait-Op ($r.SetStateAsync([Windows.Devices.Radios.RadioState]$state)) ([Windows.Devices.Radios.RadioAccessStatus]) } }; $radios = Wait-Op ([Windows.Devices.Radios.Radio]::GetRadiosAsync()) ($list) }\n" +
            "foreach ($r in $radios) { \"$($r.Kind)=$($r.State)\" }\n";

        static readonly object gate = new object();
        static int wantBrightness = -1;
        static bool settingBrightness;

        static IAudioEndpointVolume Endpoint()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
                if (enumerator.GetDefaultAudioEndpoint(0, 0, out device) != 0 || device == null) return null;
                var iid = typeof(IAudioEndpointVolume).GUID;
                object result;
                if (device.Activate(ref iid, 23, IntPtr.Zero, out result) != 0) return null;
                return result as IAudioEndpointVolume;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        public static int Volume(out bool muted)
        {
            muted = false;
            var endpoint = Endpoint();
            if (endpoint == null) return -1;
            try
            {
                float level;
                bool mute;
                if (endpoint.GetMasterVolumeLevelScalar(out level) != 0) return -1;
                if (endpoint.GetMute(out mute) == 0) muted = mute;
                return (int)Math.Round(level * 100);
            }
            catch
            {
                return -1;
            }
            finally
            {
                Marshal.ReleaseComObject(endpoint);
            }
        }

        public static void SetVolume(int percent)
        {
            var endpoint = Endpoint();
            if (endpoint == null) return;
            try
            {
                var context = Guid.Empty;
                endpoint.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, percent)) / 100f, ref context);
                if (percent > 0) endpoint.SetMute(false, ref context);
            }
            catch { }
            finally
            {
                Marshal.ReleaseComObject(endpoint);
            }
        }

        public static void SetMute(bool mute)
        {
            var endpoint = Endpoint();
            if (endpoint == null) return;
            try
            {
                var context = Guid.Empty;
                endpoint.SetMute(mute, ref context);
            }
            catch { }
            finally
            {
                Marshal.ReleaseComObject(endpoint);
            }
        }

        public static int Brightness()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\wmi"), new SelectQuery("WmiMonitorBrightness")))
                using (var results = searcher.Get())
                    foreach (ManagementObject item in results)
                        using (item) return Convert.ToInt32(item["CurrentBrightness"], CultureInfo.InvariantCulture);
            }
            catch { }
            return -1;
        }

        static void ApplyBrightness(int percent)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\wmi"), new SelectQuery("WmiMonitorBrightnessMethods")))
                using (var results = searcher.Get())
                    foreach (ManagementObject item in results)
                        using (item) item.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)Math.Max(0, Math.Min(100, percent)) });
            }
            catch { }
        }

        public static void SetBrightness(int percent)
        {
            lock (gate)
            {
                wantBrightness = percent;
                if (settingBrightness) return;
                settingBrightness = true;
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                while (true)
                {
                    int value;
                    lock (gate)
                    {
                        value = wantBrightness;
                        wantBrightness = -1;
                        if (value < 0) { settingBrightness = false; return; }
                    }
                    ApplyBrightness(value);
                }
            });
        }

        public static NetKind Network()
        {
            try
            {
                var best = NetKind.Offline;
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    bool gateway = false;
                    foreach (var address in nic.GetIPProperties().GatewayAddresses)
                    {
                        var text = address.Address.ToString();
                        if (text != "0.0.0.0" && text != "::") { gateway = true; break; }
                    }
                    if (!gateway) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) return NetKind.Wifi;
                    best = NetKind.Wired;
                }
                return best;
            }
            catch
            {
                return NetKind.Wired;
            }
        }

        static string Capture(string file, string args, int timeout)
        {
            try
            {
                var info = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage)
                };
                using (var process = Process.Start(info))
                {
                    var output = process.StandardOutput.ReadToEndAsync();
                    process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(timeout))
                    {
                        try { process.Kill(); } catch { }
                        return null;
                    }
                    return output.Wait(2000) ? output.Result : null;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void Wifi(out string ssid, out int signal)
        {
            ssid = null;
            signal = -1;
            var text = Capture(Path.Combine(Environment.SystemDirectory, "netsh.exe"), "wlan show interfaces", 5000);
            if (text == null) return;
            var name = Regex.Match(text, @"^\s*SSID\s*:\s*(.*?)\s*$", RegexOptions.Multiline);
            if (name.Success && name.Groups[1].Value.Length > 0) ssid = name.Groups[1].Value;
            var strength = Regex.Match(text, @"^\s*\S+\s*:\s*(\d{1,3})\s*%\s*$", RegexOptions.Multiline);
            if (strength.Success) signal = Math.Min(100, int.Parse(strength.Groups[1].Value, CultureInfo.InvariantCulture));
        }

        public static Dictionary<string, bool> Radios(string kind, bool on)
        {
            var states = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            string script = (kind == null ? "$kind = $null\n" : "$kind = '" + kind + "'\n$state = '" + (on ? "On" : "Off") + "'\n") + RadioScript;
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            string shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var text = Capture(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + encoded, 20000);
            if (text == null) return states;
            foreach (Match match in Regex.Matches(text, @"^(\w+)=(\w+)\s*$", RegexOptions.Multiline))
            {
                string name = match.Groups[1].Value;
                bool state = match.Groups[2].Value == "On";
                bool existing;
                states[name] = states.TryGetValue(name, out existing) ? existing || state : state;
            }
            return states;
        }

        static byte[] NightData()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(NightKey))
                {
                    var data = key == null ? null : key.GetValue("Data") as byte[];
                    if (data == null || data.Length < 25 || data[0] != 0x43 || data[1] != 0x42 || data[19] != 0x43 || data[20] != 0x42) return null;
                    if (data[18] == 0x15 && data[23] == 0x10 && data[24] == 0x00) return data;
                    if (data[18] == 0x13) return data;
                    return null;
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool? NightLight()
        {
            var data = NightData();
            if (data == null) return null;
            return data[18] == 0x15;
        }

        public static bool SetNightLight(bool on)
        {
            var data = NightData();
            if (data == null) return false;
            if ((data[18] == 0x15) == on) return true;
            var list = new List<byte>(data);
            if (on)
            {
                list[18] = 0x15;
                list.InsertRange(23, new byte[] { 0x10, 0x00 });
            }
            else
            {
                list[18] = 0x13;
                list.RemoveRange(23, 2);
            }
            for (int i = 10; i < 15; i++)
            {
                if (list[i] == 0xFF) continue;
                list[i]++;
                break;
            }
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(NightKey, true))
                {
                    if (key == null) return false;
                    key.SetValue("Data", list.ToArray(), RegistryValueKind.Binary);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static PowerStatus Power
        {
            get { return SystemInformation.PowerStatus; }
        }

        public static bool HasBattery(PowerStatus power)
        {
            if (power == null) return false;
            var status = power.BatteryChargeStatus;
            return status != BatteryChargeStatus.Unknown && (status & BatteryChargeStatus.NoSystemBattery) == 0 && power.BatteryLifePercent >= 0 && power.BatteryLifePercent <= 1;
        }

        public static void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
        }
    }
}