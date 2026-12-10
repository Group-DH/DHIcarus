/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    static class Taskbar
    {
        const uint GetStateMessage = 4, SetStateMessage = 10;
        const int AutoHide = 1;
        static bool guarded;

        static IntPtr Main
        {
            get { return Native.FindWindow("Shell_TrayWnd", null); }
        }

        static List<IntPtr> Bars()
        {
            var bars = new List<IntPtr>();
            Native.EnumWindows((hwnd, l) =>
            {
                var name = new StringBuilder(64);
                Native.GetClassName(hwnd, name, name.Capacity);
                string c = name.ToString();
                if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") bars.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return bars;
        }

        static Native.APPBARDATA Data()
        {
            return new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = Main };
        }

        static int State()
        {
            var data = Data();
            return (int)Native.SHAppBarMessage(GetStateMessage, ref data).ToUInt32();
        }

        static void SetState(int state)
        {
            var data = Data();
            data.lParam = new IntPtr(state);
            Native.SHAppBarMessage(SetStateMessage, ref data);
        }

        static bool Active(RegistryKey key)
        {
            object value = key == null ? null : key.GetValue("DockActive");
            return value is int && (int)value == 1;
        }

        public static void Hide()
        {
            if (Main == IntPtr.Zero) return;
            using (var key = Registry.CurrentUser.CreateSubKey(Settings.Key))
            {
                if (!Active(key))
                {
                    key.SetValue("TaskbarState", State(), RegistryValueKind.DWord);
                    key.SetValue("DockActive", 1, RegistryValueKind.DWord);
                }
            }
            KeepHidden();
        }

        public static void KeepHidden()
        {
            if (Main == IntPtr.Zero) return;
            int state = State();
            if ((state & AutoHide) == 0) SetState(state | AutoHide);
            foreach (var bar in Bars())
                if (Native.IsWindowVisible(bar)) Native.ShowWindow(bar, 0);
        }

        public static void Restore()
        {
            int saved = 0;
            using (var key = Registry.CurrentUser.OpenSubKey(Settings.Key, true))
            {
                if (!Active(key)) return;
                object value = key.GetValue("TaskbarState");
                if (value is int) saved = (int)value;
                key.SetValue("DockActive", 0, RegistryValueKind.DWord);
            }
            if (Main != IntPtr.Zero) SetState(saved);
            foreach (var bar in Bars()) Native.ShowWindow(bar, 8);
        }

        public static void Guard()
        {
            if (guarded) return;
            guarded = true;
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true });
            }
            catch { }
        }

        public static void RunGuard(string[] args)
        {
            int index = Array.IndexOf(args, "--guard"), pid;
            if (index < 0 || index + 1 >= args.Length || !int.TryParse(args[index + 1], out pid)) return;
            try
            {
                using (var process = Process.GetProcessById(pid)) process.WaitForExit();
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            Restore();
        }
    }
}