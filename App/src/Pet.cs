/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DHIcarus
{
    enum Mode { Walk, Idle, Think, Sleep, Drag, Fall, Climb, Hang, Peek, Code, Chat, Ride, Fly }

    sealed class Pet : LayeredForm
    {
        const float Room = 40, OX = 10, OY = 14 + Room, CW = 140, CH = 142 + Room, BodyH = CH - Room, FloorU = 122;
        const double FootU = OY + FloorU, MidU = OX + 60, HalfU = 47, HeadU = OY + 11;

        public event Action RightClicked, DoubleClicked;
        public event Action<string, bool> FileDropped;
        public bool Tired, Hot, Offline, Music, Writing, Copying, OnSocial;
        public float CopyProgress = -1;

        static readonly List<Ledge> None = new List<Ledge>();

        readonly Random rnd;
        readonly Pose pose = new Pose();
        readonly float dpi;
        readonly Bubble bubble = new Bubble();
        float scale;
        int w, h;
        Mode mode = Mode.Fall;
        double x, y, vx, vy, dvx, dvy, grabX, grabY;
        double t, modeTime, modeDur, thinkStart, thinkBase, walkPhase, stepAmp, awake, chuteStart = -1, chute, jet;
        double blinkAt, blinkStart = -9, happyStart = -9, dizzyStart = -9, lastClick = -9, cursorMoved = -9;
        double openAppsAt = -1, sayUntil = -1, nextChat, groundMoved = -9, planUntil, meetUntil;
        double squash, lean, gazeX, gazeY, bodyRot, climbTop;
        int dir = 1, clicks, side;
        bool pressed, hidden, ballistic, shouted, attending, chuteOk, jetUp;
        Point pressAt, lastCursor;
        List<Ledge> ledges = None;
        Ledge ground, plan, jump;
        double planX, jumpX;
        int planSide;
        IntPtr wall;
        CodeRun code;
        Pet partner, tagOther, mount;
        bool tagChasing, carrying;
        Prop holdProp = Prop.None;
        string holdText;
        Action holdClick;
        double holdUntil, thumbUntil = -9, worriedUntil = -9, fiveStart = -9, confettiStart = -9, confettiUntil = -9, partyUntil = -9, tagPause, rideFromX, rideFromY;
        int handSide = 1;
        SocialTarget chase;
        Action<SocialTarget> closeIt;
        double pressStart = -1, reach;

        public Pet(float size, Random rnd)
        {
            this.rnd = rnd;
            Text = "Icarus";
            dpi = Theme.Dpi;
            scale = size * dpi;
            w = (int)Math.Ceiling(CW * scale);
            h = (int)Math.Ceiling(CH * scale);
            var area = Screen.PrimaryScreen.WorkingArea;
            dir = rnd.Next(2) == 0 ? -1 : 1;
            x = area.Left + rnd.Next(Math.Max(1, area.Width - w));
            y = Math.Max(area.Top, area.Bottom - h - 320 * dpi);
            Bounds = new Rectangle((int)x, (int)y, w, h);
            Cursor = DhCursors.Grab;
            AllowDrop = true;
            blinkAt = 1.5 + rnd.NextDouble() * 3;
            nextChat = 60 + rnd.NextDouble() * 120;
            Allocate(w, h);
        }

        public bool Sleeping { get { return mode == Mode.Sleep; } }
        public bool Hidden { get { return hidden; } }
        public double Cx { get { return x + MidU * scale; } }
        public double FootY { get { return y + FootU * scale; } }
        public float PetScale { get { return scale; } }
        public IntPtr Surface { get { return ground == null ? IntPtr.Zero : ground.Hwnd; } }
        public Pet Partner { get { return partner; } }
        public bool Chatting { get { return mode == Mode.Chat; } }
        public bool Dragged { get { return mode == Mode.Drag; } }
        public double HeadTop { get { return y + (HeadU + pose.OffY) * scale; } }
        public Rectangle Rect { get { return new Rectangle((int)x, (int)(y + Room * scale), w, (int)(BodyH * scale)); } }
        public bool Tagging { get { return tagOther != null; } }
        public bool Carrying { get { return carrying; } }
        public bool Attending { get { return attending; } }
        public bool Chasing { get { return chase != null; } }

        bool Grounded
        {
            get { return mode == Mode.Walk || mode == Mode.Idle || mode == Mode.Think || mode == Mode.Sleep || mode == Mode.Peek || mode == Mode.Code || mode == Mode.Chat; }
        }

        public bool Free
        {
            get { return !hidden && (mode == Mode.Walk || mode == Mode.Idle) && plan == null && jump == null && code == null && partner == null && !pressed && !attending && tagOther == null && mount == null && !carrying && chase == null; }
        }

        public void ApplySize(float size)
        {
            double foot = FootY, center = Cx;
            scale = size * dpi;
            w = (int)Math.Ceiling(CW * scale);
            h = (int)Math.Ceiling(CH * scale);
            x = center - MidU * scale;
            y = foot - FootU * scale;
            Allocate(w, h);
        }

        public void Cheer()
        {
            if (!Grounded || mode == Mode.Code || mode == Mode.Chat) return;
            happyStart = t;
            SetMode(Mode.Idle, 1.6);
        }

        public void Sleep()
        {
            if (!Grounded || mode == Mode.Sleep || attending) return;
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

        public void Say(string text, double seconds = 3.6)
        {
            if (code != null || hidden || attending || LayeredForm.Paused || string.IsNullOrEmpty(text)) return;
            bubble.Say(text);
            sayUntil = t + seconds;
        }

        public bool StartCode()
        {
            if (!Grounded || mode == Mode.Code || mode == Mode.Chat || attending) return false;
            if (mode == Mode.Sleep) awake = 0;
            sayUntil = -1;
            code = new CodeRun(Lines.Snippets[rnd.Next(Lines.Snippets.Length)]);
            bubble.ShowCode(code);
            SetMode(Mode.Code, 999);
            return true;
        }

        public void Meet(Pet other)
        {
            partner = other;
            plan = null;
            jump = null;
            meetUntil = t + 30;
            SetMode(Mode.Walk, 999);
        }

        public bool CloseSocial(SocialTarget target, Action<SocialTarget> close)
        {
            Point aim;
            if (hidden || attending || pressed || carrying || mode == Mode.Drag || mode == Mode.Ride || !Social.Aim(target, out aim)) return false;
            EndTag();
            if (partner != null)
            {
                var other = partner;
                partner = null;
                if (other.Partner == this) other.EndMeet(false);
            }
            plan = null;
            jump = null;
            chase = target;
            closeIt = close;
            handSide = aim.X > Screen.FromPoint(aim).Bounds.Left + Screen.FromPoint(aim).Bounds.Width / 2 ? 1 : -1;
            worriedUntil = t + 1.5;
            if (mode == Mode.Climb || mode == Mode.Hang) SetMode(Mode.Fly, 0);
            else if (Grounded) SetMode(Mode.Walk, 999);
            return true;
        }

        public void CancelChase()
        {
            if (chase == null) return;
            chase = null;
            closeIt = null;
            if (mode == Mode.Fly)
            {
                vx = vy = 0;
                SetMode(Mode.Fall, 0);
            }
            else if (mode == Mode.Walk) SetMode(Mode.Idle, 1);
        }

        bool AimHand(out double hx, out double hy)
        {
            Point aim;
            hx = hy = 0;
            if (chase == null || !Social.Aim(chase, out aim)) return false;
            hx = aim.X;
            hy = aim.Y;
            return true;
        }

        public void Attend(bool on)
        {
            attending = on;
            if (on) CancelChase();
            if (!on)
            {
                if (mode == Mode.Idle) modeDur = Math.Min(modeDur, modeTime + 1.2);
                return;
            }
            if (partner != null)
            {
                var other = partner;
                partner = null;
                if (other.Partner == this) other.EndMeet(false);
            }
            sayUntil = -1;
            bubble.Clear();
            if (!Grounded) return;
            plan = null;
            jump = null;
            happyStart = t;
            SetMode(Mode.Idle, 2);
        }

        void Speak(string text, double seconds)
        {
            if (Settings.Talk) Say(text, seconds);
        }

        public void Hold(Prop prop, string text, double seconds, Action click)
        {
            holdProp = prop;
            holdText = text;
            holdUntil = t + seconds;
            holdClick = click;
        }

        public void Unhold(Prop prop)
        {
            if (holdProp != prop) return;
            holdProp = Prop.None;
            holdClick = null;
        }

        public bool Holding(Prop prop)
        {
            return holdProp == prop && t < holdUntil;
        }

        public void Thumbs(bool ok)
        {
            handSide = dir;
            if (ok)
            {
                thumbUntil = t + 2.6;
                happyStart = t;
            }
            else worriedUntil = t + 3.2;
        }

        public void HighFive(int side)
        {
            handSide = side;
            fiveStart = t;
            happyStart = t + 0.2;
        }

        public void Celebrate(double seconds)
        {
            confettiStart = t;
            confettiUntil = t + seconds;
            happyStart = t;
        }

        public bool Party(double seconds)
        {
            if (!Grounded || mode == Mode.Code || mode == Mode.Chat || attending || hidden) return false;
            partyUntil = t + seconds;
            Celebrate(seconds);
            SetMode(Mode.Idle, seconds);
            return true;
        }

        public void StartTag(Pet other, bool chasing)
        {
            tagOther = other;
            tagChasing = chasing;
            tagPause = t + (chasing ? 0.9 : 0);
            plan = null;
            jump = null;
            if (!chasing) dir = other.Cx > Cx ? -1 : 1;
            SetMode(Mode.Walk, 999);
        }

        public void SwapTag()
        {
            tagChasing = !tagChasing;
            tagPause = t + (tagChasing ? 0.9 : 0.15);
        }

        public void EndTag()
        {
            if (tagOther == null) return;
            tagOther = null;
            if (mode == Mode.Walk) SetMode(Mode.Idle, 1.2 + rnd.NextDouble());
        }

        public void ClimbOn(Pet other)
        {
            mount = other;
            other.carrying = true;
            other.plan = null;
            other.jump = null;
            if (other.Grounded) other.SetMode(Mode.Idle, 2);
            plan = null;
            jump = null;
            meetUntil = t + 20;
            SetMode(Mode.Walk, 999);
        }

        public void DropFrom(Point from)
        {
            if (attending) return;
            CancelChase();
            EndTag();
            EndRide();
            var area = Screen.FromPoint(from).Bounds;
            x = Math.Max(area.Left - OX * scale, Math.Min(area.Right - (OX + 120) * scale, from.X - MidU * scale));
            y = Math.Max(area.Top - HeadU * scale, from.Y - HeadU * scale);
            Location = new Point((int)x, (int)y);
            ground = null;
            vx = 0;
            vy = 40 * scale;
            SetMode(Mode.Fall, 0);
            ballistic = true;
            shouted = true;
        }

        void EndRide()
        {
            if (mount != null) mount.carrying = false;
            mount = null;
        }

        bool JumpUp()
        {
            double foot = FootY, cx = Cx;
            Ledge best = null;
            double bestX = 0;
            foreach (var l in ledges)
            {
                double margin = Math.Min(30 * scale, (l.Right - l.Left) / 2.0);
                double tx = Clamp(cx, l.Left + margin, l.Right - margin);
                double up = foot - l.Y;
                if (up < 30 * scale || up > 380 * scale || Math.Abs(tx - cx) > 520 * scale) continue;
                if (best == null || l.Y < best.Y) { best = l; bestX = tx; }
            }
            if (best == null) return false;
            dir = bestX >= cx ? 1 : -1;
            Launch(best, bestX);
            return true;
        }

        public void EndMeet(bool happy)
        {
            partner = null;
            if (mode == Mode.Chat || mode == Mode.Walk)
            {
                if (happy) happyStart = t;
                SetMode(Mode.Idle, 1.2 + rnd.NextDouble());
            }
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
            if (Math.Abs(c.X - pressAt.X) + Math.Abs(c.Y - pressAt.Y) > 6)
            {
                SetMode(Mode.Drag, 0);
                if (rnd.NextDouble() < 0.3) Say(Lines.OnThrow(rnd), 2);
            }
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

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            bool files = e.Data.GetDataPresent(DataFormats.FileDrop) && !attending;
            e.Effect = files ? DragDropEffects.Copy : DragDropEffects.None;
            if (!files) return;
            happyStart = t;
            Speak(Quips.DropHint(), 1.6);
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && !attending ? DragDropEffects.Copy : DragDropEffects.None;
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0 || attending) return;
            happyStart = t;
            if (FileDropped != null) FileDropped(files[0], (e.KeyState & 4) != 0);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            EndRide();
            bubble.Close();
            base.OnFormClosed(e);
        }

        void Release()
        {
            double limit = 2600 * scale;
            vx = Clamp(dvx, -limit, limit);
            vy = Clamp(dvy, -limit, limit);
            shouted = false;
            SetMode(Mode.Fall, 0);
        }

        void Poke()
        {
            double gap = SystemInformation.DoubleClickTime / 1000.0;
            clicks = t - lastClick < Math.Max(gap, 0.5) ? clicks + 1 : 1;
            lastClick = t;
            openAppsAt = clicks == 2 ? t + 0.3 : -1;
            if (attending) return;
            if (clicks == 1 && holdClick != null && t < holdUntil)
            {
                var click = holdClick;
                holdProp = Prop.None;
                holdClick = null;
                clicks = 0;
                openAppsAt = -1;
                happyStart = t;
                click();
                return;
            }
            if (clicks >= 5)
            {
                clicks = 0;
                Dizzy();
                return;
            }
            if (mode == Mode.Code || mode == Mode.Chat) return;
            if (mode == Mode.Sleep && rnd.NextDouble() < 0.5) Say(Lines.OnWake(rnd));
            else if (clicks == 1 && rnd.NextDouble() < 0.12) Say(Lines.OnPoke(rnd), 1.8);
            happyStart = t;
            if (mode == Mode.Climb || mode == Mode.Hang) return;
            if (mode != Mode.Idle) SetMode(Mode.Idle, 1.6);
            else modeDur = Math.Max(modeDur, modeTime + 1.6);
        }

        void Dizzy()
        {
            dizzyStart = t;
            if (Grounded) SetMode(Mode.Idle, 2.4);
        }

        void SetMode(Mode next, double duration)
        {
            if (mode == Mode.Code && next != Mode.Code)
            {
                code = null;
                bubble.Clear();
            }
            if (next == Mode.Think)
            {
                thinkBase = Math.Round(bodyRot / 60) * 60 % 360;
                thinkStart = t;
            }
            if (next == Mode.Sleep) awake = 0;
            if (next == Mode.Drag || next == Mode.Sleep)
            {
                chase = null;
                closeIt = null;
            }
            if (next == Mode.Fly)
            {
                pressStart = -1;
                reach = 0;
            }
            if (next == Mode.Drag || next == Mode.Fall || next == Mode.Climb || next == Mode.Fly)
            {
                ground = null;
                plan = null;
                if (next != Mode.Fall) jump = null;
                if (partner != null) partner = null;
            }
            if (next != Mode.Fall) ballistic = false;
            chuteStart = -1;
            chuteOk = next == Mode.Fall;
            jetUp = false;
            if (next == Mode.Drag || next == Mode.Fall || next == Mode.Climb || next == Mode.Sleep || next == Mode.Fly)
            {
                carrying = false;
                if (tagOther != null && next != Mode.Fall) tagOther = null;
                if (mount != null && next != Mode.Fall) EndRide();
            }
            Cursor = next == Mode.Drag ? DhCursors.Grabbing : DhCursors.Grab;
            if (next == Mode.Sleep || next == Mode.Think || next == Mode.Code) plan = null;
            mode = next;
            modeTime = 0;
            modeDur = duration;
        }

        void NextMode(Rectangle area, double lo, double hi)
        {
            if (jump != null)
            {
                Launch(jump, jumpX);
                return;
            }
            double r = rnd.NextDouble();
            if (awake > 90 && r < 0.18)
            {
                SetMode(Mode.Sleep, 25 + rnd.NextDouble() * 35);
                return;
            }
            if ((Writing || Copying) && rnd.NextDouble() < 0.7)
            {
                SetMode(Mode.Idle, 3 + rnd.NextDouble() * 4);
                return;
            }
            r = rnd.NextDouble();
            if (r < 0.06 && StartCode()) return;
            if (Settings.Roam && r < 0.14 && PlanJump()) return;
            if (Settings.Roam && r < 0.24 && PlanClimb(lo, hi)) return;
            r = rnd.NextDouble();
            if (r < 0.6)
            {
                if (rnd.NextDouble() < 0.4) dir = -dir;
                SetMode(Mode.Walk, 3 + rnd.NextDouble() * 7);
            }
            else if (r < 0.85) SetMode(Mode.Idle, 1.5 + rnd.NextDouble() * 3);
            else SetMode(Mode.Think, 1.5 * (2 + rnd.Next(2)));
        }

        bool PlanClimb(double lo, double hi)
        {
            double foot = FootY, cx = Cx, best = 700 * dpi;
            Ledge pick = null;
            double pickX = 0;
            int pickSide = 0;
            foreach (var l in ledges)
            {
                if (ground != null && l.Hwnd == ground.Hwnd) continue;
                if (l.Y > foot - 90 * scale || l.Window.Bottom < foot - 6 || l.Right - l.Left < 70 * scale) continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (s > 0 ? !l.LeftCorner : !l.RightCorner) continue;
                    double ax = s > 0 ? l.Window.Left - HalfU * scale : l.Window.Right + HalfU * scale;
                    if (ax < lo || ax > hi) continue;
                    double d = Math.Abs(ax - cx);
                    if (d < best)
                    {
                        best = d;
                        pick = l;
                        pickX = ax;
                        pickSide = s;
                    }
                }
            }
            if (pick == null) return false;
            plan = pick;
            planX = pickX;
            planSide = pickSide;
            planUntil = t + 30;
            SetMode(Mode.Walk, 999);
            return true;
        }

        bool PlanJump()
        {
            double foot = FootY, cx = Cx;
            var options = new List<Ledge>();
            var targets = new List<double>();
            foreach (var l in ledges)
            {
                if (ground != null && l.Hwnd == ground.Hwnd && Math.Abs(l.Y - ground.Y) < 3) continue;
                double margin = Math.Min(30 * scale, (l.Right - l.Left) / 2.0);
                double tx = Clamp(cx, l.Left + margin, l.Right - margin);
                double up = foot - l.Y, dx = Math.Abs(tx - cx);
                if (up > 380 * scale || up < -700 * scale || dx > 650 * scale) continue;
                if (dx < 10 * scale && Math.Abs(up) < 20 * scale) continue;
                options.Add(l);
                targets.Add(tx);
            }
            if (options.Count == 0) return false;
            int i = rnd.Next(options.Count);
            jump = options[i];
            jumpX = targets[i];
            dir = jumpX >= cx ? 1 : -1;
            squash = 1;
            SetMode(Mode.Idle, 0.28);
            return true;
        }

        void Launch(Ledge target, double tx)
        {
            jump = null;
            double g = 2600 * scale, up = FootY - target.Y;
            double apex = Math.Max(up, 0) + 60 * scale;
            double v0 = Math.Sqrt(2 * g * apex);
            double time = v0 / g + Math.Sqrt(2 * (apex - up) / g);
            ground = null;
            vx = (tx - Cx) / time;
            vy = -v0;
            SetMode(Mode.Fall, 0);
            ballistic = true;
            shouted = true;
            chuteOk = false;
            jetUp = up > 140 * scale;
        }

        void Hop(int towards)
        {
            vx = towards * 170 * scale;
            vy = -330 * scale;
            SetMode(Mode.Fall, 0);
            ballistic = true;
            shouted = true;
            chuteOk = false;
        }

        void BeginClimb(IntPtr target, int towards, Rectangle area)
        {
            wall = target;
            side = towards;
            dir = towards;
            climbTop = area.Top + area.Height * (0.2 + rnd.NextDouble() * 0.4);
            SetMode(Mode.Climb, 0);
            if (rnd.NextDouble() < 0.25) Say(Lines.OnClimb(rnd), 2);
        }

        void Drop()
        {
            ground = null;
            vx = vy = 0;
            SetMode(Mode.Fall, 0);
        }

        void Land(double surface, Ledge on)
        {
            double impact = vy / scale;
            bool hard = impact > (ballistic ? 3200 : 1700);
            y = surface - FootU * scale;
            ground = on;
            groundMoved = t;
            vx = vy = 0;
            if (hard)
            {
                squash = 1;
                SetMode(Mode.Idle, 2.4);
                Dizzy();
                if (rnd.NextDouble() < 0.5) Say(Lines.OnDizzy(rnd), 2.2);
            }
            else
            {
                squash = Math.Min(1, impact / 2400);
                SetMode(Mode.Idle, 0.6 + rnd.NextDouble());
                if (on != null && rnd.NextDouble() < 0.12) Say(Lines.OnLedge(rnd));
            }
        }

        void FollowGround(bool check)
        {
            Rectangle r;
            if (!Surfaces.TryBounds(ground.Hwnd, out r) || r.Top - BodyH * scale * 0.9 < Screen.FromRectangle(r).WorkingArea.Top)
            {
                Drop();
                return;
            }
            if (r != ground.Window)
            {
                x += r.Left - ground.Window.Left;
                ground = ground.Moved(r);
                groundMoved = t;
            }
            if (check && t - groundMoved > 0.6)
            {
                double cx = Cx;
                Ledge found = null;
                foreach (var l in ledges)
                    if (l.Hwnd == ground.Hwnd && Math.Abs(l.Y - ground.Y) <= 2 && cx >= l.Left - 2 && cx <= l.Right + 2) { found = l; break; }
                if (found == null) Drop();
                else ground = found;
            }
        }

        public void Step(double dt, bool check, bool fullscreen, List<Ledge> surfaces)
        {
            if (!IsHandleCreated || IsDisposed) return;
            ledges = Settings.Roam ? surfaces : None;
            if (check)
            {
                if (fullscreen != hidden)
                {
                    hidden = fullscreen;
                    if (hidden) { Hide(); bubble.Clear(); sayUntil = -1; } else Show();
                }
                if (!hidden && !carrying)
                {
                    KeepOnTop();
                    bubble.KeepOnTop();
                }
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
            var screen = Screen.FromPoint(new Point((int)Cx, (int)(y + (Room + BodyH / 2) * scale)));
            var area = Surfaces.Area(screen);
            double left = area.Left - (OX + 13) * scale;
            double right = area.Right - (OX + 107) * scale;
            double mx = cursor.X - (x + (OX + 60) * scale);
            double my = cursor.Y - (y + (OY + 59) * scale);
            double md = Math.Sqrt(mx * mx + my * my) + 0.001;
            double near = md / scale;

            if (ground != null && Grounded) FollowGround(check);
            if (ground != null && !Settings.Roam && Grounded) Drop();
            double lo = ground != null ? ground.Left : area.Left + HalfU * scale;
            double hi = ground != null ? ground.Right : area.Right - HalfU * scale;
            double surface = ground != null ? ground.Y : area.Bottom;

            if (mode == Mode.Drag && (Control.MouseButtons & MouseButtons.Left) == 0)
            {
                pressed = false;
                Release();
            }
            if (openAppsAt > 0 && t >= openAppsAt)
            {
                openAppsAt = -1;
                if (DoubleClicked != null) DoubleClicked();
            }
            if (sayUntil > 0 && t >= sayUntil)
            {
                sayUntil = -1;
                if (code == null) bubble.Clear();
            }
            if (Settings.Talk && t >= nextChat)
            {
                nextChat = t + 150 + rnd.NextDouble() * 270;
                if (mode == Mode.Idle || mode == Mode.Walk) Say(Lines.Chatter(rnd), 4.2);
            }

            if (chase != null && mode != Mode.Walk && mode != Mode.Fly && mode != Mode.Fall && mode != Mode.Drag && mode != Mode.Ride)
            {
                if (mode == Mode.Climb || mode == Mode.Hang) SetMode(Mode.Fly, 0);
                else SetMode(Mode.Walk, 999);
            }

            switch (mode)
            {
                case Mode.Fly:
                {
                    double hx, hy;
                    if (!AimHand(out hx, out hy))
                    {
                        CancelChase();
                        break;
                    }
                    double tx = hx - (OX + 60 + handSide * 52) * scale, ty = hy - (OY + 46) * scale;
                    double dx = tx - x, dy = ty - y, d = Math.Sqrt(dx * dx + dy * dy);
                    double step = Math.Min(d, Math.Max(600, Math.Min(1800, d * 2.5)) * scale * Math.Min(1, 0.3 + modeTime) * dt);
                    if (d > 0.5)
                    {
                        x += dx / d * step;
                        y += dy / d * step;
                    }
                    dir = handSide;
                    bool there = d < 6 * scale;
                    reach += ((d < 90 * scale ? 1 : 0) - reach) * Math.Min(1, dt * 8);
                    if (there && pressStart < 0) pressStart = t;
                    if (pressStart >= 0 && closeIt != null && t - pressStart > 0.35)
                    {
                        var close = closeIt;
                        closeIt = null;
                        squash = 0.7;
                        happyStart = t + 0.2;
                        close(chase);
                    }
                    if ((pressStart >= 0 && t - pressStart > 0.95) || modeTime > 12)
                    {
                        chase = null;
                        closeIt = null;
                        vx = vy = 0;
                        SetMode(Mode.Fall, 0);
                    }
                    break;
                }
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
                    double before = FootY;
                    vy += 2600 * scale * dt;
                    if (chuteStart >= 0)
                    {
                        vy += (190 * scale - vy) * Math.Min(1, dt * 7);
                        vx += (Math.Sin(t * 1.7) * 45 * scale - vx) * Math.Min(1, dt * 2);
                    }
                    else if (!ballistic) vx *= Math.Max(0, 1 - 0.6 * dt);
                    x += vx * dt;
                    y += vy * dt;
                    if (x < left) { x = left; vx = Math.Abs(vx) * 0.45; }
                    if (x > right) { x = right; vx = -Math.Abs(vx) * 0.45; }
                    double ceiling = area.Top - (Room + BodyH * 0.3) * scale;
                    if (y < ceiling && vy < 0) { y = ceiling; vy = Math.Abs(vy) * 0.3; }
                    if (!shouted && Math.Abs(vx) + Math.Abs(vy) > 2200 * scale)
                    {
                        shouted = true;
                        if (rnd.NextDouble() < 0.5) Say(Lines.OnThrow(rnd), 1.6);
                    }
                    double foot = FootY, cx = Cx;
                    Ledge hit = null;
                    if (vy > 0)
                        foreach (var l in ledges)
                            if (l.Y >= before - 1 && l.Y <= foot && cx >= l.Left && cx <= l.Right && (hit == null || l.Y < hit.Y)) hit = l;
                    if (hit != null) Land(hit.Y, hit);
                    else if (foot >= area.Bottom) Land(area.Bottom, null);
                    else if (chuteStart < 0 && chuteOk && vy > 420 * scale && Below(foot, cx, area.Bottom) - foot > 300 * scale)
                    {
                        chuteStart = t;
                        if (rnd.NextDouble() < 0.35) Speak(Quips.Parachute(rnd), 1.6);
                    }
                    break;
                }
                case Mode.Ride:
                {
                    if (mount == null || mount.IsDisposed || mount.Hidden || mount.Dragged || !mount.carrying)
                    {
                        EndRide();
                        Drop();
                        break;
                    }
                    double tx = mount.Cx - MidU * scale, ty = mount.HeadTop + 3 * scale - FootU * scale;
                    double k = Math.Min(1, modeTime / 0.4), e = k * k * (3 - 2 * k);
                    x = rideFromX + (tx - rideFromX) * e;
                    y = rideFromY + (ty - rideFromY) * e - Math.Sin(Math.PI * k) * 40 * scale;
                    if (k >= 1 && modeTime - 0.4 < dt) Speak(Quips.RideView(), 2.2);
                    if (modeTime > modeDur)
                    {
                        var below = mount;
                        EndRide();
                        below.Cheer();
                        if (Settings.Roam && JumpUp()) Speak(Quips.RideThanks(), 2);
                        else Hop(rnd.Next(2) == 0 ? -1 : 1);
                    }
                    break;
                }
                case Mode.Walk:
                {
                    if (chase != null)
                    {
                        double hx, hy;
                        if (!AimHand(out hx, out hy))
                        {
                            CancelChase();
                            break;
                        }
                        double gap = hx - handSide * 52 * scale - Cx;
                        if (Math.Abs(gap) < 8 * scale || modeTime > 3.5)
                        {
                            SetMode(Mode.Fly, 0);
                            break;
                        }
                        dir = gap > 0 ? 1 : -1;
                    }
                    else if (tagOther != null)
                    {
                        if (tagOther.IsDisposed || tagOther.tagOther != this || tagOther.Surface != Surface) { EndTag(); break; }
                        if (t < tagPause) break;
                        double gap = tagOther.Cx - Cx;
                        dir = tagChasing ? (gap >= 0 ? 1 : -1) : (gap >= 0 ? -1 : 1);
                    }
                    else if (mount != null)
                    {
                        double gap = mount.Cx - Cx;
                        if (mount.IsDisposed || !mount.carrying || mount.Surface != Surface || !mount.Grounded || t > meetUntil) { EndRide(); SetMode(Mode.Idle, 1); break; }
                        dir = gap >= 0 ? 1 : -1;
                        if (Math.Abs(gap) <= 30 * scale)
                        {
                            rideFromX = x;
                            rideFromY = y;
                            ground = null;
                            KeepOnTop();
                            SetMode(Mode.Ride, 3.5 + rnd.NextDouble() * 3);
                            break;
                        }
                    }
                    else if (partner != null)
                    {
                        double gap = partner.Cx - Cx;
                        if (partner.Partner != this || t > meetUntil || partner.Surface != Surface) { EndMeet(false); break; }
                        dir = gap >= 0 ? 1 : -1;
                        if (Math.Abs(gap) <= 108 * scale)
                        {
                            SetMode(Mode.Chat, 999);
                            break;
                        }
                    }
                    else if (plan != null)
                    {
                        double gap = planX - Cx;
                        if (t > planUntil) plan = null;
                        else if (Math.Abs(gap) < 3)
                        {
                            x += gap;
                            var target = plan;
                            plan = null;
                            BeginClimb(target.Hwnd, planSide, area);
                            break;
                        }
                        else dir = gap > 0 ? 1 : -1;
                    }
                    double speed = chase != null ? 2 : tagOther != null ? (tagChasing ? 1.9 : 1.5) : Tired ? 0.6 : 1;
                    x += dir * 62 * scale * dt * speed;
                    walkPhase += dt * 11 * speed;
                    double cx = Cx;
                    if (cx <= lo || cx >= hi)
                    {
                        x += Clamp(cx, lo, hi) - cx;
                        int edge = cx <= lo ? -1 : 1;
                        plan = null;
                        if (chase != null) SetMode(Mode.Fly, 0);
                        else if (tagOther != null) dir = -edge;
                        else if (mount != null) { EndRide(); dir = -edge; }
                        else if (partner != null) EndMeet(false);
                        else if (ground == null)
                        {
                            if (Settings.Roam && rnd.NextDouble() < 0.3) BeginClimb(IntPtr.Zero, edge, area);
                            else dir = -edge;
                        }
                        else
                        {
                            dir = edge;
                            SetMode(Mode.Peek, 0.9 + rnd.NextDouble() * 0.9);
                        }
                    }
                    else if (chase == null && plan == null && partner == null && tagOther == null && mount == null && near < 120 && recent && modeTime > 0.4) SetMode(Mode.Idle, 2 + rnd.NextDouble() * 2);
                    else if (chase == null && plan == null && partner == null && tagOther == null && mount == null && modeTime > modeDur) NextMode(area, lo, hi);
                    break;
                }
                case Mode.Climb:
                case Mode.Hang:
                {
                    double wallX, top;
                    if (wall != IntPtr.Zero)
                    {
                        Rectangle r;
                        if (!Surfaces.TryBounds(wall, out r) || r.Bottom < FootY - 10 || r.Top > FootY + 4)
                        {
                            Drop();
                            break;
                        }
                        wallX = side > 0 ? r.Left : r.Right;
                        top = r.Top;
                    }
                    else
                    {
                        wallX = side > 0 ? area.Right : area.Left;
                        top = climbTop;
                    }
                    x = wallX - side * HalfU * scale - MidU * scale;
                    if (mode == Mode.Hang)
                    {
                        if (modeTime > modeDur)
                        {
                            vx = -side * 120 * scale;
                            vy = -120 * scale;
                            SetMode(Mode.Fall, 0);
                            if (rnd.NextDouble() < 0.4) Say(Lines.OnThrow(rnd), 1.6);
                        }
                        break;
                    }
                    y -= 210 * scale * Math.Min(1, modeTime / 0.6) * dt;
                    if (FootY <= top)
                    {
                        y = top - FootU * scale;
                        if (wall != IntPtr.Zero)
                        {
                            vx = side * 260 * scale;
                            vy = -420 * scale;
                            SetMode(Mode.Fall, 0);
                            ballistic = true;
                            shouted = true;
                            chuteOk = false;
                            jetUp = true;
                        }
                        else
                        {
                            SetMode(Mode.Hang, 3 + rnd.NextDouble() * 5);
                            if (rnd.NextDouble() < 0.4) Say(Lines.OnHang(rnd));
                        }
                    }
                    break;
                }
                case Mode.Code:
                    code.Advance(dt, rnd);
                    if (code.Finished)
                    {
                        var outcome = code.Snippet.Outcome;
                        code = null;
                        bubble.Clear();
                        if (outcome == Outcome.Sleep) SetMode(Mode.Sleep, 30 + rnd.NextDouble() * 30);
                        else if (outcome == Outcome.Think) SetMode(Mode.Think, 4.5);
                        else if (outcome == Outcome.Dizzy) { SetMode(Mode.Idle, 2.4); Dizzy(); }
                        else { happyStart = t; SetMode(Mode.Idle, 1.6); }
                    }
                    break;
                case Mode.Chat:
                    if (partner == null || partner.Partner != this) EndMeet(false);
                    else dir = partner.Cx >= Cx ? 1 : -1;
                    break;
                case Mode.Peek:
                    if (modeTime > modeDur)
                    {
                        double r = rnd.NextDouble();
                        if (r < 0.4) { dir = -dir; SetMode(Mode.Walk, 2 + rnd.NextDouble() * 5); }
                        else if (r < 0.85 || !PlanJump()) Hop(dir);
                    }
                    break;
                default:
                    if (mode == Mode.Idle && ((near < 120 && recent && jump == null) || attending || carrying)) modeDur = Math.Max(modeDur, modeTime + 0.5);
                    if (modeTime > modeDur) NextMode(area, lo, hi);
                    break;
            }

            if (Grounded)
            {
                if (ground != null) y = ground.Y - FootU * scale;
                else if (y + FootU * scale < surface - 1)
                {
                    vx = vy = 0;
                    SetMode(Mode.Fall, 0);
                }
                else y = surface - FootU * scale;
                if (Grounded)
                {
                    double cx = Cx;
                    x += Clamp(cx, lo, hi) - cx;
                }
            }

            Animate(dt, md, mx, my, near, recent);
            Present();
            double above = chute > 0.5 ? 64 : Copying ? 22 : 0;
            if (bubble.Active)
                bubble.Place(Cx, y + (HeadU + pose.OffY - above) * scale, x + (OX + 13) * scale, x + (OX + 107) * scale, screen.Bounds, dt);
        }

        double Below(double foot, double cx, double floor)
        {
            double best = floor;
            foreach (var l in ledges)
                if (l.Y > foot && l.Y < best && cx >= l.Left && cx <= l.Right) best = l.Y;
            return best;
        }

        void Animate(double dt, double md, double mx, double my, double near, bool recent)
        {
            bool airborne = mode == Mode.Drag || mode == Mode.Fall || mode == Mode.Hang || mode == Mode.Climb || mode == Mode.Fly;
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
            else if (mode == Mode.Code)
            {
                gx = Math.Sin(t * 1.7) * 2;
                gy = 5;
            }
            else if (mode == Mode.Peek)
            {
                gx = dir * 6;
                gy = 7;
                leanTarget = dir * 9;
            }
            else if (mode == Mode.Climb)
            {
                gx = side * 2;
                gy = -7;
                leanTarget = side * 4 + Math.Sin(t * 2.4) * 3;
            }
            else if (mode == Mode.Hang)
            {
                double reach = Math.Min(1, md / 220) * 8;
                gx = mx / md * reach;
                gy = my / md * reach;
                leanTarget = Math.Sin(t * 1.8) * 4;
            }
            else if (mode == Mode.Chat)
            {
                gx = dir * 7;
                gy = 0;
                leanTarget = dir * 3;
            }
            else if (mode == Mode.Drag)
            {
                gx = Clamp(dvx / scale * 0.004, -6, 6);
                gy = 4;
                leanTarget = Clamp(dvx / scale * 0.012, -12, 12);
            }
            else if (mode == Mode.Fly)
            {
                gx = handSide * 6;
                gy = -3;
                leanTarget = handSide * 5 + Math.Sin(t * 2.4) * 2;
            }
            else if (mode == Mode.Fall && chuteStart >= 0)
            {
                gy = 6;
                leanTarget = Math.Sin(t * 1.7) * 7;
            }
            else if (mode == Mode.Fall)
            {
                gy = vy < 0 ? -5 : 5;
                leanTarget = Clamp(vx / scale * 0.01, -10, 10);
            }
            else if (mode == Mode.Walk && (plan != null || partner != null || chase != null || !(near < 300 && recent)))
            {
                gx = dir * 5;
                gy = 1;
            }
            else if (attending && !(near < 400 && recent))
            {
                gx = 0;
                gy = -7;
            }
            else
            {
                double reach = Math.Min(1, md / 220) * 8;
                gx = mx / md * reach;
                gy = my / md * reach;
                if (mode == Mode.Idle && near < 160 && recent) leanTarget = mx > 0 ? 7 : -7;
                if (!(near < 260 && recent))
                {
                    if (Writing && Grounded) { gx = 3; gy = 7; }
                    else if (Copying) { gx = 0; gy = -7; }
                }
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
            if (mode == Mode.Climb || mode == Mode.Hang || mode == Mode.Fly) pose.OffY = (float)(Math.Sin(t * 3.2) * 2.5);
            if (mode == Mode.Code && code != null && code.Typing)
                pose.OffY = (float)(-Math.Abs(Math.Sin(t * 22)) * 1.2);
            if (mode == Mode.Chat && partner != null && bubble.Speaking)
                pose.OffY = (float)(-Math.Abs(Math.Sin(t * 10)) * 1.5);
            if (happy)
            {
                double hp = (t - happyStart) / 0.6;
                if (hp < 1) pose.OffY -= (float)(10 * Math.Sin(Math.PI * hp));
            }
            if (Music && !dizzy && (mode == Mode.Idle || mode == Mode.Think || mode == Mode.Code || mode == Mode.Chat))
            {
                pose.OffY -= (float)(Math.Abs(Math.Sin(t * Math.PI * 2)) * 2.5);
                pose.Lean += (float)(Math.Sin(t * Math.PI) * 3);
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
            pose.Laptop = mode == Mode.Code;
            pose.Headphones = Music;
            pose.Notes = Music && pose.Z < 0 ? (float)t : -1;
            pose.Loading = Copying;
            pose.Progress = CopyProgress;
            double jetTarget = mode == Mode.Climb || mode == Mode.Hang || mode == Mode.Fly || (mode == Mode.Fall && jetUp && vy < 0) ? 1 : 0;
            jet += (jetTarget - jet) * Math.Min(1, dt * 10);
            double chuteTarget = mode == Mode.Fall && chuteStart >= 0 ? 1 : 0;
            chute += (chuteTarget - chute) * Math.Min(1, dt * (chuteTarget > chute ? 6 : 12));
            pose.Jet = jet < 0.03 ? 0 : (float)jet;
            pose.Chute = chute < 0.03 ? 0 : (float)chute;
            bool occupied = mode == Mode.Code || mode == Mode.Climb || mode == Mode.Hang || mode == Mode.Sleep || mode == Mode.Ride || attending;
            if (holdProp != Prop.None && t >= holdUntil) { holdProp = Prop.None; holdClick = null; }
            var prop = Prop.None;
            if (!occupied)
            {
                if (holdProp != Prop.None) prop = holdProp;
                else if (Writing && Grounded) prop = Prop.Letter;
                else if (Hot && Grounded) prop = Prop.Fan;
                else if (Offline && (mode == Mode.Idle || mode == Mode.Peek || mode == Mode.Think)) prop = Prop.Cable;
            }
            pose.Prop = prop;
            pose.PropText = prop == holdProp ? holdText : null;
            pose.PropPhase = (float)t;
            pose.Sweat = (Tired || Hot) && mode != Mode.Sleep;
            if (Tired && pose.Expression == Expr.Normal) pose.EyeOpen *= 0.62f;
            if ((t < worriedUntil || (OnSocial && chase == null && mode != Mode.Sleep)) && pose.Expression == Expr.Normal) pose.Expression = Expr.Worried;
            float hand = 0;
            bool thumb = false;
            if (t < thumbUntil)
            {
                double left = thumbUntil - t;
                hand = (float)Math.Min(1, Math.Min(2.6 - left, left) / 0.25);
                thumb = true;
            }
            else
            {
                double fp = t - fiveStart;
                if (fp >= 0 && fp < 1.15) hand = (float)(fp < 0.25 ? fp / 0.25 : fp < 0.9 ? 1 : 1 - (fp - 0.9) / 0.25);
            }
            if (mode == Mode.Fly)
            {
                hand = (float)reach;
                thumb = false;
            }
            pose.HandUp = occupied ? 0 : hand;
            pose.Thumb = thumb;
            pose.HandSide = handSide;
            pose.Confetti = t < confettiUntil ? (float)(t - confettiStart) : -1;
            if (t < partyUntil && Grounded)
            {
                pose.OffY -= (float)(Math.Abs(Math.Sin(t * 9)) * 6);
                pose.Lean += (float)(Math.Sin(t * 4.5) * 8);
            }
            pose.Outline = 1.2f * dpi / scale;
            pose.Shadow = airborne || mode == Mode.Climb || mode == Mode.Ride ? 0 : 0.2f;
            pose.ShadowScale = Math.Max(0.6f, 1 + pose.OffY / 40);
        }

        void Present()
        {
            if (Gfx == null) return;
            Gfx.Clear(Color.Transparent);
            Gfx.ResetTransform();
            Gfx.ScaleTransform(scale, scale);
            Gfx.TranslateTransform(OX, OY);
            Painter.Draw(Gfx, pose);
            Blit((int)Math.Round(x), (int)Math.Round(y));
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