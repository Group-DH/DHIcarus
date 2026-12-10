/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DHIcarus
{
    abstract class LayeredForm : Form
    {
        IntPtr memDc, dib, oldBitmap;
        Bitmap canvas;
        protected Graphics Gfx;
        protected int SurfaceW, SurfaceH;

        protected LayeredForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
        }

        protected virtual int ExtraExStyle { get { return 0; } }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x08000000 | ExtraExStyle;
                return cp;
            }
        }

        protected void Allocate(int w, int h)
        {
            w = Math.Max(1, w);
            h = Math.Max(1, h);
            if (Gfx != null && w == SurfaceW && h == SurfaceH) return;
            FreeSurface();
            SurfaceW = w;
            SurfaceH = h;
            var info = new Native.BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            memDc = Native.CreateCompatibleDC(screen);
            Native.ReleaseDC(IntPtr.Zero, screen);
            IntPtr bits;
            dib = Native.CreateDIBSection(memDc, ref info, 0, out bits, IntPtr.Zero, 0);
            oldBitmap = Native.SelectObject(memDc, dib);
            canvas = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            Gfx = Graphics.FromImage(canvas);
        }

        protected void FreeSurface()
        {
            if (Gfx != null) { Gfx.Dispose(); Gfx = null; }
            if (canvas != null) { canvas.Dispose(); canvas = null; }
            if (memDc != IntPtr.Zero)
            {
                Native.SelectObject(memDc, oldBitmap);
                Native.DeleteObject(dib);
                Native.DeleteDC(memDc);
                memDc = IntPtr.Zero;
            }
        }

        protected void Blit(int x, int y)
        {
            Blit(x, y, 255);
        }

        protected void Blit(int x, int y, byte alpha)
        {
            if (Gfx == null || !IsHandleCreated) return;
            Gfx.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT(x, y);
            var size = new Native.SIZE(SurfaceW, SurfaceH);
            var src = new Native.POINT(0, 0);
            var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, screen, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            Native.ReleaseDC(IntPtr.Zero, screen);
        }

        public static bool Paused;

        public void KeepOnTop()
        {
            if (!Paused && IsHandleCreated && Visible) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            FreeSurface();
            base.OnFormClosed(e);
        }
    }
}