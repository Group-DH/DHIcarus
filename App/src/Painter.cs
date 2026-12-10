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
    enum Expr { Normal, Happy, Dizzy }

    sealed class Pose
    {
        public float OffX, OffY, Lean, BodyRot, GazeX, GazeY;
        public float SqX = 1, SqY = 1, Breathe = 1, EyeOpen = 1;
        public float FootLX, FootRX, FootLLift, FootRLift;
        public float Shadow = 0.2f, ShadowScale = 1, Z = -1, Outline;
        public bool Feet = true, Laptop;
        public Expr Expression = Expr.Normal;
    }

    static class Painter
    {
        public static readonly Color Body = Color.FromArgb(79, 148, 240);
        static readonly Color Foot = Body;
        static readonly PointF[] Hex = { new PointF(60, 26), new PointF(92, 44), new PointF(92, 80), new PointF(60, 98), new PointF(28, 80), new PointF(28, 44) };
        static readonly Font ZFont = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel);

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
            if (p.Laptop) DrawLaptop(g, p.Outline);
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
                    float eh = Math.Max(2f, 26 * p.EyeOpen);
                    Capsule(g, b, 46, 59, 12, eh);
                    Capsule(g, b, 74, 59, 12, eh);
                }
            }
            g.Restore(root);
        }

        // A small laptop in front of Icarus, seen from the back, with the Group DH hexagon on the lid.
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