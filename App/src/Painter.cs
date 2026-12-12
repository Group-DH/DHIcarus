/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace DHIcarus
{
    enum Expr { Normal, Happy, Dizzy, Worried }

    enum Prop { None, Envelope, Sign, Fan, Cable, Letter }

    sealed class Pose
    {
        public float OffX, OffY, Lean, BodyRot, GazeX, GazeY;
        public float SqX = 1, SqY = 1, Breathe = 1, EyeOpen = 1;
        public float FootLX, FootRX, FootLLift, FootRLift;
        public float Shadow = 0.2f, ShadowScale = 1, Z = -1, Outline;
        public bool Feet = true, Laptop, Sweat, Thumb, Headphones, Loading;
        public Expr Expression = Expr.Normal;
        public Prop Prop = Prop.None;
        public string PropText;
        public float PropPhase, HandUp, Confetti = -1, Progress = -1, Jet, Chute, Notes = -1;
        public int HandSide = 1;
    }

    static class Painter
    {
        public static readonly Color Body = Color.FromArgb(79, 148, 240);
        static readonly Color Foot = Body;
        static readonly PointF[] Hex = { new PointF(60, 26), new PointF(92, 44), new PointF(92, 80), new PointF(60, 98), new PointF(28, 80), new PointF(28, 44) };
        static readonly Font ZFont = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel);
        static readonly Font SignFont = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        static readonly Font BadgeFont = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel);
        static readonly Color Ink = Color.FromArgb(38, 45, 60);
        static readonly Color Red = Color.FromArgb(229, 72, 77);
        static readonly Color Metal = Color.FromArgb(58, 66, 84);
        static readonly Color Orange = Color.FromArgb(255, 159, 10);
        static readonly Color Deep = Color.FromArgb(40, 100, 190);
        static readonly Color[] ConfettiColors = { Color.FromArgb(79, 148, 240), Color.FromArgb(255, 159, 10), Color.FromArgb(229, 72, 77), Color.FromArgb(27, 175, 122), Color.FromArgb(232, 123, 164), Color.FromArgb(237, 161, 0) };

        public static void Draw(Graphics g, Pose p)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            var root = g.Save();
            if (p.Shadow > 0)
            {
                using (var b = new SolidBrush(Color.FromArgb((int)(255 * p.Shadow), 0, 0, 0)))
                {
                    float sw = 62 * p.ShadowScale, sh = 9 * p.ShadowScale;
                    g.FillEllipse(b, 60 - sw / 2, 122 - sh / 2, sw, sh);
                }
            }
            g.TranslateTransform(p.OffX, p.OffY);
            g.TranslateTransform(60, 122);
            g.RotateTransform(p.Lean);
            g.ScaleTransform(p.SqX, p.SqY);
            g.TranslateTransform(-60, -122);
            if (p.Chute > 0) DrawChute(g, p);
            if (p.Jet > 0) DrawJetpack(g, p);
            if (p.Outline > 0)
            {
                DrawFeet(g, p, Color.White, p.Outline);
                DrawBody(g, p, Color.White, p.Outline);
            }
            DrawFeet(g, p, Foot, 0);
            DrawBody(g, p, Body, 0);
            if (p.Z >= 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    double ph = (p.Z / 2.6 + i * 0.5) % 1;
                    double a = ph < 0.3 ? ph / 0.3 : 1 - (ph - 0.3) / 0.7;
                    var zs = g.Save();
                    g.TranslateTransform((float)(92 + i * 6 + 10 * ph), (float)(4 - 16 * ph));
                    float zf = i == 0 ? 1f : 0.7f;
                    g.ScaleTransform(zf, zf);
                    using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, a))), Body)))
                        g.DrawString("z", ZFont, b, 0, 0);
                    g.Restore(zs);
                }
            }
            if (p.Notes >= 0) DrawNotes(g, p.Notes);
            if (p.Headphones) DrawHeadphones(g, p.Outline);
            if (p.Chute > 0) DrawChuteHands(g, p);
            if (p.Laptop) DrawLaptop(g, p.Outline);
            if (p.Prop != Prop.None) DrawProp(g, p);
            if (p.HandUp > 0) DrawRaisedHand(g, p);
            var face = g.Save();
            g.TranslateTransform(p.GazeX, p.GazeY);
            if (p.Expression == Expr.Happy)
            {
                using (var pen = new Pen(Color.White, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawBezier(pen, 40, 63, 44, 55.67f, 48, 55.67f, 52, 63);
                    g.DrawBezier(pen, 68, 63, 72, 55.67f, 76, 55.67f, 80, 63);
                }
            }
            else if (p.Expression == Expr.Dizzy)
            {
                using (var pen = new Pen(Color.White, 6.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, 40, 52, 52, 64);
                    g.DrawLine(pen, 52, 52, 40, 64);
                    g.DrawLine(pen, 68, 52, 80, 64);
                    g.DrawLine(pen, 80, 52, 68, 64);
                }
            }
            else
            {
                using (var b = new SolidBrush(Color.White))
                {
                    float eh = Math.Max(2f, (p.Expression == Expr.Worried ? 20 : 26) * p.EyeOpen);
                    Capsule(g, b, 46, 59 + (p.Expression == Expr.Worried ? 3 : 0), 12, eh);
                    Capsule(g, b, 74, 59 + (p.Expression == Expr.Worried ? 3 : 0), 12, eh);
                }
                if (p.Expression == Expr.Worried)
                    using (var pen = new Pen(Color.White, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(pen, 39, 44, 51, 40);
                        g.DrawLine(pen, 81, 44, 69, 40);
                    }
            }
            g.Restore(face);
            if (p.Sweat) DrawSweat(g, p.PropPhase);
            g.Restore(root);
            if (p.Loading) DrawLoading(g, p);
            if (p.Confetti >= 0) DrawConfetti(g, p.Confetti);
        }

        static void DrawLoading(Graphics g, Pose p)
        {
            var st = g.Save();
            g.TranslateTransform(p.OffX, p.OffY);
            float o = p.Outline;
            var bar = new RectangleF(18, -18, 84, 16);
            if (o > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(bar, o, o), 8 + o);
            Theme.FillRounded(g, Color.White, bar, 8);
            var inner = RectangleF.Inflate(bar, -3.5f, -3.5f);
            if (p.Progress >= 0)
            {
                float fill = Math.Max(inner.Height, inner.Width * Math.Min(1, p.Progress));
                Theme.FillRounded(g, Body, new RectangleF(inner.Left, inner.Top, fill, inner.Height), inner.Height / 2);
            }
            else
            {
                float seg = inner.Width * 0.38f, pos = (p.PropPhase * 0.7f) % 1;
                float left = Math.Max(inner.Left, inner.Left - seg + (inner.Width + seg) * pos);
                float right = Math.Min(inner.Right, inner.Left + (inner.Width + seg) * pos);
                if (right - left > 1) Theme.FillRounded(g, Body, new RectangleF(left, inner.Top, right - left, inner.Height), Math.Min(inner.Height, right - left) / 2);
            }
            Theme.StrokeRounded(g, Body, bar, 8, 2.4f);
            g.Restore(st);
        }

        static void DrawHeadphones(Graphics g, float o)
        {
            if (o > 0)
                using (var pen = new Pen(Color.White, 8 + o * 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, 12, 2, 96, 100, 198, 144);
            using (var pen = new Pen(Metal, 8) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pen, 12, 2, 96, 100, 198, 144);
            for (int s = -1; s <= 1; s += 2)
            {
                var cup = new RectangleF(60 + s * 47 - 10, 38, 20, 32);
                if (o > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(cup, o, o), 9 + o);
                Theme.FillRounded(g, Metal, cup, 9);
                Theme.FillRounded(g, Orange, RectangleF.Inflate(cup, -6, -9), 3);
            }
        }

        static void DrawNotes(Graphics g, float time)
        {
            for (int i = 0; i < 2; i++)
            {
                double ph = (time / 2.2 + i * 0.5) % 1;
                double a = ph < 0.25 ? ph / 0.25 : 1 - (ph - 0.25) / 0.75;
                float x = i == 0 ? (float)(-2 - 8 * ph) : (float)(108 + 8 * ph), y = (float)(30 - 34 * ph);
                using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, a))), Body)))
                using (var pen = new Pen(b, 2.6f))
                {
                    var st = g.Save();
                    g.TranslateTransform(x, y);
                    g.RotateTransform(-20);
                    g.FillEllipse(b, -5, -3.5f, 10, 7);
                    g.Restore(st);
                    g.DrawLine(pen, x + 4, y - 1, x + 4, y - 17);
                    g.DrawBezier(pen, x + 4, y - 17, x + 9, y - 14, x + 11, y - 11, x + 8, y - 6);
                }
            }
        }

        static void DrawChute(Graphics g, Pose p)
        {
            float c = Math.Min(1, p.Chute), o = p.Outline;
            int alpha = (int)(255 * Math.Min(1, c * 1.6f));
            var st = g.Save();
            g.TranslateTransform(60, 60);
            g.ScaleTransform(0.25f + 0.75f * c, 0.3f + 0.7f * c);
            g.TranslateTransform(-60, -60);
            using (var pen = new Pen(Color.FromArgb(alpha, 150, 160, 178), 1.8f))
            {
                g.DrawLine(pen, 5, -20, 14, 58);
                g.DrawLine(pen, 33, -21, 16, 56);
                g.DrawLine(pen, 87, -21, 104, 56);
                g.DrawLine(pen, 115, -20, 106, 58);
            }
            var dome = new RectangleF(2, -52, 116, 64);
            using (var path = new GraphicsPath())
            {
                path.AddArc(dome, 180, 180);
                for (int i = 3; i >= 0; i--) path.AddArc(2 + i * 29, -25, 29, 10, 0, -180);
                path.CloseFigure();
                if (o > 0) using (var pen = new Pen(Color.FromArgb(alpha, Color.White), 2.4f + o * 2) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                using (var b = new SolidBrush(Color.FromArgb(alpha, Body))) g.FillPath(b, path);
                var clip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (var b = new SolidBrush(Color.FromArgb(alpha, Color.White)))
                {
                    g.FillPie(b, dome.X, dome.Y, dome.Width, dome.Height, 225, 45);
                    g.FillPie(b, dome.X, dome.Y, dome.Width, dome.Height, 315, 45);
                }
                g.Clip = clip;
                clip.Dispose();
                using (var pen = new Pen(Color.FromArgb(alpha, Deep), 2.4f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
            g.Restore(st);
        }

        static void DrawChuteHands(Graphics g, Pose p)
        {
            Hand(g, 15, 57, p.Outline);
            Hand(g, 105, 57, p.Outline);
        }

        static void DrawJetpack(Graphics g, Pose p)
        {
            float j = Math.Min(1, p.Jet), o = p.Outline;
            for (int s = -1; s <= 1; s += 2)
            {
                float cx = 60 + s * 50;
                var tank = new RectangleF(cx - 9, 46, 18, 40);
                if (o > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(tank, o, o), 9 + o);
                Theme.FillRounded(g, Metal, tank, 9);
                using (var b = new SolidBrush(Orange)) g.FillRectangle(b, tank.Left, 56, tank.Width, 5);
                Theme.FillRounded(g, Ink, new RectangleF(cx - 6, 84, 12, 7), 2);
                float flick = (float)(Math.Sin(p.PropPhase * 41 + s) + Math.Sin(p.PropPhase * 23 + s * 2)) * 0.5f;
                float len = (20 + 6 * flick) * j;
                if (len < 2) continue;
                Flame(g, cx, 91, 6.5f, len, Orange);
                Flame(g, cx, 91, 3.2f, len * 0.55f, Color.FromArgb(255, 226, 120));
            }
        }

        static void Flame(Graphics g, float cx, float top, float half, float len, Color color)
        {
            using (var path = new GraphicsPath())
            using (var b = new SolidBrush(color))
            {
                path.AddBezier(cx - half, top, cx - half, top + len * 0.5f, cx - half * 0.3f, top + len * 0.8f, cx, top + len);
                path.AddBezier(cx, top + len, cx + half * 0.3f, top + len * 0.8f, cx + half, top + len * 0.5f, cx + half, top);
                path.CloseFigure();
                g.FillPath(b, path);
            }
        }

        static void DrawProp(Graphics g, Pose p)
        {
            float o = p.Outline;
            switch (p.Prop)
            {
                case Prop.Envelope:
                {
                    var r = new RectangleF(36, 82, 48, 32);
                    if (o > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(r, o, o), 4 + o);
                    Theme.FillRounded(g, Color.White, r, 4);
                    using (var pen = new Pen(Color.FromArgb(200, 208, 220), 2.4f) { LineJoin = LineJoin.Round })
                    {
                        Theme.StrokeRounded(g, Color.FromArgb(200, 208, 220), r, 4, 1.4f);
                        g.DrawLines(pen, new[] { new PointF(r.Left + 3, r.Top + 4), new PointF(60, 100), new PointF(r.Right - 3, r.Top + 4) });
                    }
                    Hand(g, r.Left - 2, 102, o);
                    Hand(g, r.Right + 2, 102, o);
                    if (!string.IsNullOrEmpty(p.PropText))
                    {
                        float d = p.PropText.Length > 1 ? 24 : 20;
                        var badge = new RectangleF(r.Right - d / 2 - 2, r.Top - d / 2 - 1, d, d);
                        using (var b = new SolidBrush(Red)) g.FillEllipse(b, badge);
                        using (var pen = new Pen(Color.White, 2)) g.DrawEllipse(pen, badge);
                        using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString(p.PropText, BadgeFont, Brushes.White, new RectangleF(badge.X, badge.Y + 0.5f, badge.Width, badge.Height), f);
                    }
                    break;
                }
                case Prop.Sign:
                {
                    float sway = (float)Math.Sin(p.PropPhase * 2.2) * 2;
                    var r = new RectangleF(26, 74 + sway, 68, 36);
                    if (o > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(r, o, o), 5 + o);
                    Theme.FillRounded(g, Color.White, r, 5);
                    Theme.StrokeRounded(g, Body, r, 5, 3);
                    using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    using (var b = new SolidBrush(Ink))
                        g.DrawString(p.PropText ?? "", SignFont, b, new RectangleF(r.X, r.Y + 1, r.Width, r.Height), f);
                    Hand(g, r.Left + 2, r.Bottom, o);
                    Hand(g, r.Right - 2, r.Bottom, o);
                    break;
                }
                case Prop.Fan:
                {
                    var st = g.Save();
                    g.TranslateTransform(96, 96);
                    g.RotateTransform((float)(-35 + Math.Sin(p.PropPhase * 14) * 22));
                    for (int i = 0; i < 5; i++)
                    {
                        using (var path = new GraphicsPath())
                        {
                            float a0 = -150 + i * 24;
                            path.AddPie(-24, -24, 48, 48, a0, 24);
                            using (var b = new SolidBrush(i % 2 == 0 ? Color.FromArgb(255, 159, 10) : Color.FromArgb(255, 196, 92))) g.FillPath(b, path);
                        }
                    }
                    using (var pen = new Pen(Ink, 2.4f)) g.DrawLine(pen, 0, 0, 0, 8);
                    g.Restore(st);
                    Hand(g, 96, 100, o);
                    break;
                }
                case Prop.Letter:
                {
                    var r = new RectangleF(32, 76, 56, 42);
                    if (o > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(r, o, o), 4 + o);
                    Theme.FillRounded(g, Color.White, r, 4);
                    Theme.StrokeRounded(g, Color.FromArgb(200, 208, 220), r, 4, 1.4f);
                    float cycle = (p.PropPhase % 4.5f) / 4.5f * 3;
                    int line = Math.Min(2, (int)cycle);
                    float part = cycle - line, x0 = r.Left + 7, tipX = x0, tipY = r.Top + 11;
                    using (var pen = new Pen(Color.FromArgb(120, 132, 152), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        for (int i = 0; i <= line; i++)
                        {
                            float ly = r.Top + 11 + i * 10, full = i == 2 ? 26 : 40, len = i < line ? full : full * part;
                            var points = new System.Collections.Generic.List<PointF>();
                            for (float x = 0; x <= len; x += 2) points.Add(new PointF(x0 + x, ly + (float)Math.Sin(x * 0.7 + i) * 1.6f));
                            if (points.Count > 1) g.DrawLines(pen, points.ToArray());
                            if (i == line && points.Count > 0) { tipX = points[points.Count - 1].X; tipY = points[points.Count - 1].Y; }
                        }
                    Hand(g, r.Left - 1, r.Bottom - 8, o);
                    DrawPencil(g, tipX, tipY, o);
                    break;
                }
                case Prop.Cable:
                {
                    float swing = (float)Math.Sin(p.PropPhase * 2.5) * 3;
                    using (var pen = new Pen(Ink, 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawBezier(pen, 100, 98, 104 + swing, 108, 92 + swing, 116, 112 + swing, 122);
                    var plug = new RectangleF(95, 76, 12, 15);
                    using (var b = new SolidBrush(Ink)) g.FillRectangle(b, plug);
                    using (var pen = new Pen(Color.FromArgb(200, 208, 220), 2.4f))
                    {
                        g.DrawLine(pen, 98.5f, 76, 98.5f, 69);
                        g.DrawLine(pen, 103.5f, 76, 103.5f, 69);
                    }
                    using (var pen = new Pen(Ink, 3.5f)) g.DrawLine(pen, 101, 91, 100, 98);
                    Hand(g, 101, 95, o);
                    break;
                }
            }
        }

        static void DrawPencil(Graphics g, float tx, float ty, float o)
        {
            var st = g.Save();
            g.TranslateTransform(tx, ty);
            g.RotateTransform(35);
            if (o > 0)
                using (var b = new SolidBrush(Color.White))
                {
                    g.FillPolygon(b, new[] { new PointF(-o * 1.5f, 0), new PointF(9, -4.5f - o), new PointF(9, 4.5f + o) });
                    g.FillRectangle(b, 8, -4.5f - o, 33 + o, 9 + o * 2);
                }
            using (var b = new SolidBrush(Color.FromArgb(240, 205, 160))) g.FillPolygon(b, new[] { new PointF(0, 0), new PointF(9, -4.5f), new PointF(9, 4.5f) });
            using (var b = new SolidBrush(Ink)) g.FillPolygon(b, new[] { new PointF(0, 0), new PointF(3.5f, -1.75f), new PointF(3.5f, 1.75f) });
            using (var b = new SolidBrush(Color.FromArgb(255, 196, 40))) g.FillRectangle(b, 9, -4.5f, 25, 9);
            using (var b = new SolidBrush(Color.FromArgb(232, 123, 164))) g.FillRectangle(b, 34, -4.5f, 7, 9);
            Hand(g, 15, 0, o);
            g.Restore(st);
        }

        static void DrawRaisedHand(Graphics g, Pose p)
        {
            float k = Math.Min(1, p.HandUp);
            float hx = 60 + p.HandSide * (40 + 12 * k), hy = 92 - 46 * k;
            if (p.Thumb)
            {
                hx = 60 + p.HandSide * 44;
                hy = 96 - 30 * k;
                float edge = Math.Max(2, p.Outline);
                using (var b = new SolidBrush(Foot))
                using (var thumb = Theme.Rounded(new RectangleF(hx - 4.5f + p.HandSide * 2, hy - 21, 9, 18), 4.5f))
                {
                    using (var pen = new Pen(Color.White, edge * 2)) g.DrawPath(pen, thumb);
                    g.FillPath(b, thumb);
                    g.FillEllipse(Brushes.White, hx - 9 - edge, hy - 8 - edge, 18 + edge * 2, 16 + edge * 2);
                    g.FillEllipse(b, hx - 9, hy - 8, 18, 16);
                }
                return;
            }
            Hand(g, hx, hy, p.Outline);
            if (!p.Thumb && k > 0.92)
                using (var pen = new Pen(Color.FromArgb(255, 196, 92), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (int i = 0; i < 5; i++)
                    {
                        double a = -Math.PI / 2 + (i - 2) * 0.55;
                        float cx = hx + p.HandSide * 8, cy = hy - 6;
                        g.DrawLine(pen, cx + (float)Math.Cos(a) * 10, cy + (float)Math.Sin(a) * 10, cx + (float)Math.Cos(a) * 16, cy + (float)Math.Sin(a) * 16);
                    }
        }

        static void Hand(Graphics g, float cx, float cy, float outline)
        {
            if (outline > 0) g.FillEllipse(Brushes.White, cx - 7 - outline, cy - 7 - outline, 14 + outline * 2, 14 + outline * 2);
            using (var b = new SolidBrush(Foot)) g.FillEllipse(b, cx - 7, cy - 7, 14, 14);
        }

        static void DrawSweat(Graphics g, float phase)
        {
            float drip = (phase * 0.6f) % 1;
            using (var path = new GraphicsPath())
            {
                float x = 90, y = 30 + drip * 14;
                path.AddBezier(x, y - 9, x - 6, y, x - 5, y + 6, x, y + 6);
                path.AddBezier(x, y + 6, x + 5, y + 6, x + 6, y, x, y - 9);
                using (var b = new SolidBrush(Color.FromArgb((int)(230 * (1 - drip * 0.6)), 164, 210, 255))) g.FillPath(b, path);
            }
        }

        static void DrawConfetti(Graphics g, float age)
        {
            for (int i = 0; i < 26; i++)
            {
                double seed = i * 12.9898;
                double r1 = Frac(Math.Sin(seed) * 43758.5453), r2 = Frac(Math.Sin(seed * 1.7) * 23421.631), r3 = Frac(Math.Sin(seed * 2.3) * 9631.17);
                double life = (age * (0.8 + r3 * 0.5) + r1) % 1.6;
                if (life > 1.25) continue;
                float x = (float)(-6 + r2 * 132 + Math.Sin(age * 3 + i) * 5);
                float y = (float)(-14 + life * 120);
                var st = g.Save();
                g.TranslateTransform(x, y);
                g.RotateTransform((float)(age * 240 * (r3 - 0.5) + i * 40));
                using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1, (1.25 - life) * 3)), ConfettiColors[i % ConfettiColors.Length]))) g.FillRectangle(b, -3, -1.6f, 6, 3.2f);
                g.Restore(st);
            }
        }

        static double Frac(double v)
        {
            return Math.Abs(v - Math.Floor(v));
        }

        static void DrawLaptop(Graphics g, float outline)
        {
            var lid = new RectangleF(33, 80, 54, 34);
            if (outline > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(lid, outline, outline), 5 + outline);
            Theme.FillRounded(g, Color.FromArgb(38, 45, 60), lid, 5);
            var hex = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI / 3 * i - Math.PI / 2;
                hex[i] = new PointF((float)(60 + Math.Cos(a) * 7), (float)(97 + Math.Sin(a) * 7));
            }
            using (var pen = new Pen(Color.White, 3) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, hex);
            var deck = new RectangleF(27, 112, 66, 6);
            if (outline > 0) Theme.FillRounded(g, Color.White, RectangleF.Inflate(deck, outline, outline), 3 + outline);
            Theme.FillRounded(g, Color.FromArgb(58, 66, 84), deck, 3);
        }

        static void DrawFeet(Graphics g, Pose p, Color color, float grow)
        {
            if (!p.Feet) return;
            using (var b = new SolidBrush(color))
            {
                g.FillEllipse(b, 46 + p.FootLX - 11 - grow, 115 - p.FootLLift - 7 - grow, 22 + grow * 2, 14 + grow * 2);
                g.FillEllipse(b, 74 + p.FootRX - 11 - grow, 115 - p.FootRLift - 7 - grow, 22 + grow * 2, 14 + grow * 2);
            }
        }

        static void DrawBody(Graphics g, Pose p, Color color, float grow)
        {
            var state = g.Save();
            g.TranslateTransform(60, 62);
            g.RotateTransform(p.BodyRot);
            g.ScaleTransform(p.Breathe, p.Breathe);
            g.TranslateTransform(-60, -62);
            using (var path = new GraphicsPath())
            using (var b = new SolidBrush(color))
            using (var pen = new Pen(color, 30 + grow * 2) { LineJoin = LineJoin.Round })
            {
                path.AddPolygon(Hex);
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            g.Restore(state);
        }

        static void Capsule(Graphics g, Brush b, float cx, float cy, float w, float h)
        {
            float d = Math.Min(w, h);
            float x = cx - w / 2, y = cy - h / 2;
            using (var path = new GraphicsPath())
            {
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x + w - d, y, d, d, 270, 90);
                path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
                path.AddArc(x, y + h - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(b, path);
            }
        }
    }
}