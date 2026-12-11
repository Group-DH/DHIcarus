/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DHIcarus
{
    static class Taskbar
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage, uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint message, ref APPBARDATA data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int command);

        public static void Restore()
        {
            try
            {
                int saved = -1;
                using (var key = Registry.CurrentUser.OpenSubKey(Settings.Key, true))
                {
                    if (key == null) return;
                    object active = key.GetValue("DockActive"), state = key.GetValue("TaskbarState");
                    if (active is int && (int)active == 1) saved = state is int ? (int)state : 0;
                    foreach (var name in new[] { "DockActive", "TaskbarState", "Dock", "DockPins" }) key.DeleteValue(name, false);
                }
                if (saved < 0) return;
                IntPtr main = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
                if (main != IntPtr.Zero)
                {
                    var data = new APPBARDATA { cbSize = Marshal.SizeOf(typeof(APPBARDATA)), hWnd = main, lParam = new IntPtr(saved) };
                    SHAppBarMessage(10, ref data);
                }
                foreach (var name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                    for (IntPtr bar = FindWindowEx(IntPtr.Zero, IntPtr.Zero, name, null); bar != IntPtr.Zero; bar = FindWindowEx(IntPtr.Zero, bar, name, null))
                        ShowWindow(bar, 8);
            }
            catch { }
        }
    }
}