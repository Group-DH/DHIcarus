/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class Summon : NativeWindow, IDisposable
    {
        const string Title = "GroupDH.DHIcarus.Summon";
        const int WM_COPYDATA = 0x004A;
        const int Magic = 0x44484943;

        [StructLayout(LayoutKind.Sequential)]
        struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, ref COPYDATASTRUCT lParam, int flags, int timeout, out IntPtr result);

        public event Action<Point> Requested;

        public Summon()
        {
            CreateHandle(new CreateParams { Caption = Title, Parent = new IntPtr(-3) });
        }

        public static Point? Parse(string[] args)
        {
            int at = Array.IndexOf(args, "--drop");
            if (at < 0 || at + 2 >= args.Length) return null;
            int x, y;
            if (!int.TryParse(args[at + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) || !int.TryParse(args[at + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) return null;
            var p = new Point(x, y);
            foreach (var screen in Screen.AllScreens)
                if (screen.Bounds.Contains(p)) return p;
            return null;
        }

        public static bool Send(Point at)
        {
            var target = FindWindowEx(new IntPtr(-3), IntPtr.Zero, null, Title);
            if (target == IntPtr.Zero) return false;
            var data = new[] { at.X, at.Y };
            var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var cds = new COPYDATASTRUCT { dwData = new IntPtr(Magic), cbData = 8, lpData = handle.AddrOfPinnedObject() };
                IntPtr result;
                return SendMessageTimeout(target, WM_COPYDATA, IntPtr.Zero, ref cds, 0x2, 3000, out result) != IntPtr.Zero;
            }
            finally { handle.Free(); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_COPYDATA)
            {
                var cds = (COPYDATASTRUCT)Marshal.PtrToStructure(m.LParam, typeof(COPYDATASTRUCT));
                if (cds.dwData == new IntPtr(Magic) && cds.cbData == 8 && cds.lpData != IntPtr.Zero)
                {
                    var data = new int[2];
                    Marshal.Copy(cds.lpData, data, 0, 2);
                    var p = new Point(data[0], data[1]);
                    bool onScreen = false;
                    foreach (var screen in Screen.AllScreens) if (screen.Bounds.Contains(p)) onScreen = true;
                    if (onScreen && Requested != null) Requested(p);
                    m.Result = new IntPtr(1);
                    return;
                }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            DestroyHandle();
        }
    }
}