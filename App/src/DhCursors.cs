/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DHIcarus
{
    static class DhCursors
    {
        [StructLayout(LayoutKind.Sequential)]
        struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO info);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

        static readonly Dictionary<string, Cursor> Made = new Dictionary<string, Cursor>();

        public static Cursor Auto { get { return Get("auto", 3, 3, Cursors.Default); } }
        public static Cursor Pointer { get { return Get("pointer", 10, 2, Cursors.Hand); } }
        public static Cursor Text { get { return Get("text", 12, 12, Cursors.IBeam); } }
        public static Cursor Grab { get { return Get("grab", 12, 12, Cursors.Hand); } }
        public static Cursor Grabbing { get { return Get("grabbing", 12, 12, Cursors.Hand); } }
        public static Cursor Wait { get { return Get("wait", 3, 3, Cursors.WaitCursor); } }

        static Cursor Get(string name, int hotX, int hotY, Cursor fallback)
        {
            Cursor cursor;
            if (Made.TryGetValue(name, out cursor)) return cursor;
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("cursors." + name + ".png"))
                using (var source = new Bitmap(stream))
                {
                    int size = Math.Max(24, (int)Math.Round(24 * Theme.Dpi));
                    using (var image = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    using (var mask = new Bitmap(size, size))
                    {
                        using (var g = Graphics.FromImage(image))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(source, 0, 0, size, size);
                        }
                        var info = new ICONINFO
                        {
                            fIcon = false,
                            xHotspot = hotX * size / 24,
                            yHotspot = hotY * size / 24,
                            hbmColor = image.GetHbitmap(Color.FromArgb(0, 0, 0, 0)),
                            hbmMask = mask.GetHbitmap()
                        };
                        IntPtr handle = CreateIconIndirect(ref info);
                        DeleteObject(info.hbmColor);
                        DeleteObject(info.hbmMask);
                        cursor = handle == IntPtr.Zero ? fallback : new Cursor(handle);
                    }
                }
            }
            catch { cursor = fallback; }
            Made[name] = cursor;
            return cursor;
        }
    }
}
