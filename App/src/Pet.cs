/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DHIcarus
{
    enum Mode { Walk, Idle, Think, Sleep, Drag, Fall }

    sealed class Pet : Form
    {
        const float OX = 10, OY = 14, CW = 140, CH = 142, FloorU = 122;

        public event Action RightClicked;

        readonly Random rnd;
        readonly Pose pose = new Pose();
        readonly float dpi;
        float scale;
        int w, h;
        IntPtr memDc, dib, oldBitmap;
        Bitmap canvas;
        Graphics gfx;
        Mode mode = Mode.Fall;
        double x, y, vx, vy, dvx, dvy, grabX, grabY;
        double t, modeTime, modeDur, thinkStart, thinkBase, walkPhase, stepAmp, awake;
        double blinkAt, blinkStart = -9, happyStart = -9, dizzyStart = -9, lastClick = -9, cursorMoved = -9;
        double squash, lean, gazeX, gazeY, bodyRot;
        int dir = 1, clicks;
        bool pressed, hidden;
        Point pressAt, lastCursor;

        public Pet(float size, Random rnd)
        {
            this.rnd = rnd;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "Icarus";
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
            scale = size * dpi;
            w = (int)Math.Ceiling(CW * scale);
            h = (int)Math.Ceiling(CH * scale);
            var area = Screen.PrimaryScreen.WorkingArea;
            dir = rnd.Next(2) == 0 ? -1 : 1;
            x = area.Left + rnd.Next(Math.Max(1, area.Width - w));
            y = Math.Max(area.Top, area.Bottom - h - 320 * dpi);
            Bounds = new Rectangle((int)x, (int)y, w, h);
            blinkAt = 1.5 + rnd.NextDouble() * 3;
            CreateSurface();
        }

        public bool Sleeping { get { return mode == Mode.Sleep; } }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80;
                return cp;
            }
        }

        void CreateSurface()
        {
            FreeSurface();
            var info = new Native.BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            memDc = Native.CreateCompatibleDC(screen);
            Native.ReleaseDC(IntPtr.Zero, screen);
            IntPtr bits;
            dib = Native.CreateDIBSection(memDc, ref info, 0, out bits, IntPtr.Zero, 0);
            oldBitmap = Native.SelectObject(memDc, dib);
            canvas = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            gfx = Graphics.FromImage(canvas);
        }

        void FreeSurface()
        {
            if (gfx != null) { gfx.Dispose(); gfx = null; }
            if (canvas != null) { canvas.Dispose(); canvas = null; }
            if (memDc != IntPtr.Zero)
            {
                Native.SelectObject(memDc, oldBitmap);
                Native.DeleteObject(dib);
                Native.DeleteDC(memDc);
                memDc = IntPtr.Zero;
            }
        }

        public void ApplySize(float size)
        {
            double bottom = y + h, center = x + w / 2.0;
            scale = size * dpi;
            w = (int)Math.Ceiling(CW * scale);
            h = (int)Math.Ceiling(CH * scale);
            x = center - w / 2.0;
            y = bottom - h;
            CreateSurface();
        }

        public void Cheer()
        {
            if (mode == Mode.Drag || mode == Mode.Fall) return;
            happyStart = t;
            SetMode(Mode.Idle, 1.6);
        }

        public void Sleep()
        {
            if (mode == Mode.Drag || mode == Mode.Fall || mode == Mode.Sleep) return;
            SetMode(Mode.Sleep, 40 + rnd.NextDouble() * 40);
        }

        public void Wake()
        {
            if (mode != Mode.Sleep) return;
            happyStart = t;
            SetMode(Mode.Idle, 1.4);
        }

        public void ToggleSleep()
        {
            if (mode == Mode.Sleep) Wake(); else Sleep();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            pressed = true;
            pressAt = Cursor.Position;
            grabX = pressAt.X - x;
            grabY = pressAt.Y - y;
            dvx = dvy = 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed || mode == Mode.Drag) return;
            var c = Cursor.Position;
            if (Math.Abs(c.X - pressAt.X) + Math.Abs(c.Y - pressAt.Y) > 6) SetMode(Mode.Drag, 0);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                if (RightClicked != null) RightClicked();
                return;
            }
            if (e.Button != MouseButtons.Left || !pressed) return;
            pressed = false;
            if (mode == Mode.Drag) Release(); else Poke();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            FreeSurface();
            base.OnFormClosed(e);
        }

        void Release()
        {
            double limit = 2600 * scale;
            vx = Clamp(dvx, -limit, limit);
            vy = Clamp(dvy, -limit, limit);
            SetMode(Mode.Fall, 0);
        }

        void Poke()
        {
            clicks = t - lastClick < 0.5 ? clicks + 1 : 1;
            lastClick = t;
            if (clicks >= 5)
            {
                clicks = 0;
                Dizzy();
                return;
            }
            happyStart = t;
            if (mode != Mode.Idle) SetMode(Mode.Idle, 1.6);
            else modeDur = Math.Max(modeDur, modeTime + 1.6);
        }

        void Dizzy()
        {
            dizzyStart = t;
            SetMode(Mode.Idle, 2.4);
        }

        void SetMode(Mode next, double duration)
        {
            if (next == Mode.Think)
            {
                thinkBase = Math.Round(bodyRot / 60) * 60 % 360;
                thinkStart = t;
            }
            if (next == Mode.Sleep) awake = 0;
            mode = next;
            modeTime = 0;
            modeDur = duration;
        }

        void NextMode()
        {
            double r = rnd.NextDouble();
            if (awake > 90 && r < 0.18)
            {
                SetMode(Mode.Sleep, 25 + rnd.NextDouble() * 35);
                return;
            }
            if (r < 0.6)
            {
                if (rnd.NextDouble() < 0.4) dir = -dir;
                SetMode(Mode.Walk, 3 + rnd.NextDouble() * 7);
            }
            else if (r < 0.85) SetMode(Mode.Idle, 1.5 + rnd.NextDouble() * 3);
            else SetMode(Mode.Think, 1.5 * (2 + rnd.Next(2)));
        }

        public void Step(double dt, bool housekeeping, bool fullscreen)
        {
            if (!IsHandleCreated || IsDisposed) return;
            if (housekeeping)
            {
                if (fullscreen != hidden)
                {
                    hidden = fullscreen;
                    if (hidden) Hide(); else Show();
                }
                if (!hidden) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
            }
            if (hidden) return;
            t += dt;
            modeTime += dt;
            if (mode != Mode.Sleep) awake += dt;

            var cursor = Cursor.Position;
            if (cursor != lastCursor)
            {
                lastCursor = cursor;
                cursorMoved = t;
            }
            bool recent = t - cursorMoved < 3;
            var area = Screen.FromPoint(new Point((int)(x + w / 2.0), (int)(y + h / 2.0))).WorkingArea;
            double floor = area.Bottom - (OY + FloorU) * scale;
            double left = area.Left - (OX + 13) * scale;
            double right = area.Right - (OX + 107) * scale;
            double mx = cursor.X - (x + (OX + 60) * scale);
            double my = cursor.Y - (y + (OY + 59) * scale);
            double md = Math.Sqrt(mx * mx + my * my) + 0.001;
            double near = md / scale;

            if (mode == Mode.Drag && (Control.MouseButtons & MouseButtons.Left) == 0)
            {
                pressed = false;
                Release();
            }

            switch (mode)
            {
                case Mode.Drag:
                {
                    double tx = cursor.X - grabX, ty = cursor.Y - grabY;
                    double k = Math.Min(1, dt * 18);
                    dvx += ((tx - x) / dt - dvx) * k;
                    dvy += ((ty - y) / dt - dvy) * k;
                    x = tx;
                    y = ty;
                    break;
                }
                case Mode.Fall:
                {
                    vy += 2600 * scale * dt;
                    vx *= Math.Max(0, 1 - 0.6 * dt);
                    x += vx * dt;
                    y += vy * dt;
                    if (x < left) { x = left; vx = Math.Abs(vx) * 0.45; }
                    if (x > right) { x = right; vx = -Math.Abs(vx) * 0.45; }
                    double ceiling = area.Top - h * 0.3;
                    if (y < ceiling && vy < 0) { y = ceiling; vy = Math.Abs(vy) * 0.3; }
                    if (y >= floor)
                    {
                        double impact = vy / scale;
                        y = floor;
                        vx = vy = 0;
                        if (impact > 1700)
                        {
                            squash = 1;
                            Dizzy();
                        }
                        else
                        {
                            squash = Math.Min(1, impact / 1700);
                            SetMode(Mode.Idle, 0.6 + rnd.NextDouble());
                        }
                    }
                    break;
                }
                case Mode.Walk:
                    x += dir * 62 * scale * dt;
                    walkPhase += dt * 11;
                    if (x <= left) { x = left; dir = 1; }
                    if (x >= right) { x = right; dir = -1; }
                    if (near < 120 && recent && modeTime > 0.4) SetMode(Mode.Idle, 2 + rnd.NextDouble() * 2);
                    else if (modeTime > modeDur) NextMode();
                    break;
                default:
                    if (mode == Mode.Idle && near < 120 && recent) modeDur = Math.Max(modeDur, modeTime + 0.5);
                    if (modeTime > modeDur) NextMode();
                    break;
            }

            if (mode != Mode.Drag && mode != Mode.Fall)
            {
                if (y < floor - 1)
                {
                    vx = vy = 0;
                    SetMode(Mode.Fall, 0);
                }
                else y = floor;
                x = Clamp(x, left, right);
            }

            bool airborne = mode == Mode.Drag || mode == Mode.Fall;
            bool dizzy = t - dizzyStart < 2.0;
            bool happy = !dizzy && t - happyStart < 1.3;

            if (t >= blinkAt)
            {
                blinkStart = t;
                blinkAt = t + 2.5 + rnd.NextDouble() * 4.5;
            }
            double open = 1;
            double bp = (t - blinkStart) / 0.18;
            if (bp >= 0 && bp < 1) open = 1 - 0.9 * Math.Sin(Math.PI * bp);

            double gx = 0, gy = 0, leanTarget = 0;
            if (mode == Mode.Sleep)
            {
                gy = 6;
                open = 0.16;
            }
            else if (mode == Mode.Think)
            {
                gx = 4;
                gy = -6;
            }
            else if (mode == Mode.Drag)
            {
                gx = Clamp(dvx / scale * 0.004, -6, 6);
                gy = 4;
                leanTarget = Clamp(dvx / scale * 0.012, -12, 12);
            }
            else if (mode == Mode.Fall)
            {
                gy = vy < 0 ? -5 : 5;
                leanTarget = Clamp(vx / scale * 0.01, -10, 10);
            }
            else if (mode == Mode.Walk && !(near < 300 && recent))
            {
                gx = dir * 5;
                gy = 1;
            }
            else
            {
                double reach = Math.Min(1, md / 220) * 8;
                gx = mx / md * reach;
                gy = my / md * reach;
                if (mode == Mode.Idle && near < 160 && recent) leanTarget = mx > 0 ? 7 : -7;
            }

            gazeX += (gx - gazeX) * Math.Min(1, dt * 12);
            gazeY += (gy - gazeY) * Math.Min(1, dt * 12);
            lean += (leanTarget - lean) * Math.Min(1, dt * 8);
            stepAmp += ((mode == Mode.Walk ? 1 : 0) - stepAmp) * Math.Min(1, dt * 10);
            squash = Math.Max(0, squash - dt * 3);

            if (mode == Mode.Think)
            {
                double elapsed = t - thinkStart;
                double ph = (elapsed % 1.5) / 1.5;
                int cycles = (int)(elapsed / 1.5);
                double spin;
                if (ph < 0.32) spin = 60 * EaseBack(ph / 0.32);
                else if (ph < 0.5) spin = 60;
                else if (ph < 0.82) spin = 60 + 60 * EaseBack((ph - 0.5) / 0.32);
                else spin = 120;
                bodyRot = thinkBase + cycles * 120 + spin;
            }
            else
            {
                double snap = Math.Round(bodyRot / 60) * 60;
                bodyRot += (snap - bodyRot) * Math.Min(1, dt * 10);
            }

            double sway = Math.Sin(walkPhase);
            pose.OffX = 0;
            pose.OffY = (float)(-Math.Abs(sway) * 3 * stepAmp);
            pose.FootLLift = (float)(Math.Max(0, sway) * 6 * stepAmp);
            pose.FootRLift = (float)(Math.Max(0, -sway) * 6 * stepAmp);
            pose.FootLX = (float)(-Math.Cos(walkPhase) * 4 * dir * stepAmp);
            pose.FootRX = (float)(Math.Cos(walkPhase) * 4 * dir * stepAmp);
            pose.Lean = (float)(lean + sway * 4 * stepAmp);
            if (airborne)
            {
                double swing = Math.Sin(t * 9) * 2.5;
                pose.FootLLift = (float)(-4 + swing);
                pose.FootRLift = (float)(-4 - swing);
                pose.FootLX = -3;
                pose.FootRX = 3;
            }
            if (happy)
            {
                double hp = (t - happyStart) / 0.6;
                if (hp < 1) pose.OffY -= (float)(10 * Math.Sin(Math.PI * hp));
            }
            if (dizzy)
            {
                double dp = t - dizzyStart;
                if (dp < 0.5) pose.OffX = (float)(6 * Math.Sin(dp * 2 * Math.PI / 0.2) * (1 - dp / 0.5));
                pose.Lean += (float)(Math.Sin(t * 6) * 5);
            }
            pose.SqX = (float)(1 + 0.2 * squash);
            pose.SqY = (float)(1 - 0.2 * squash);
            pose.BodyRot = (float)bodyRot;
            pose.Breathe = (float)(1 + 0.0175 * (1 - Math.Cos(2 * Math.PI * t / (mode == Mode.Sleep ? 5.5 : 4.2))));
            pose.GazeX = (float)gazeX;
            pose.GazeY = (float)gazeY;
            pose.EyeOpen = (float)open;
            pose.Expression = dizzy ? Expr.Dizzy : happy ? Expr.Happy : Expr.Normal;
            pose.Z = mode == Mode.Sleep ? (float)t : -1;
            pose.Outline = 1.2f * dpi / scale;
            pose.Shadow = airborne ? 0 : 0.2f;
            pose.ShadowScale = Math.Max(0.6f, 1 + pose.OffY / 40);
            Present();
        }

        void Present()
        {
            if (gfx == null) return;
            gfx.Clear(Color.Transparent);
            gfx.ResetTransform();
            gfx.ScaleTransform(scale, scale);
            gfx.TranslateTransform(OX, OY);
            Painter.Draw(gfx, pose);
            gfx.Flush(FlushIntention.Sync);
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT((int)Math.Round(x), (int)Math.Round(y));
            var size = new Native.SIZE(w, h);
            var src = new Native.POINT(0, 0);
            var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, screen, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            Native.ReleaseDC(IntPtr.Zero, screen);
        }

        static double EaseBack(double p)
        {
            const double c = 1.70158 * 1.525;
            return p < 0.5
                ? Math.Pow(2 * p, 2) * ((c + 1) * 2 * p - c) / 2
                : (Math.Pow(2 * p - 2, 2) * ((c + 1) * (p * 2 - 2) + c) + 2) / 2;
        }

        static double Clamp(double v, double min, double max)
        {
            return v < min ? min : v > max ? max : v;
        }
    }
}