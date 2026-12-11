/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DHIcarus
{
    static class Glyphs
    {
        public static void Draw(Graphics g, string name, RectangleF box, Color color)
        {
            Draw(g, name, box, color, 3);
        }

        public static void Draw(Graphics g, string name, RectangleF box, Color color, int level)
        {
            if (name == "night")
            {
                var smooth = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Icons.Draw(g, "moon", box, color);
                g.SmoothingMode = smooth;
                return;
            }
            var state = g.Save();
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            var faint = Color.FromArgb(Math.Max(40, color.A * 30 / 100), color);
            using (var p = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var dim = new Pen(faint, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(color))
            {
                switch (name)
                {
                    case "start":
                        g.DrawPolygon(p, Hexagon(12, 12, 9.4f));
                        g.FillPolygon(b, Hexagon(12, 12, 4.2f));
                        break;
                    case "trash":
                        g.DrawLine(p, 4, 7, 20, 7);
                        g.DrawLines(p, new[] { new PointF(9, 7), new PointF(9, 4.5f), new PointF(15, 4.5f), new PointF(15, 7) });
                        g.DrawLines(p, new[] { new PointF(6, 7), new PointF(7, 20), new PointF(17, 20), new PointF(18, 7) });
                        g.DrawLine(p, 10, 11, 10, 16.5f);
                        g.DrawLine(p, 14, 11, 14, 16.5f);
                        break;
                    case "wifi":
                        g.DrawArc(level >= 3 ? p : dim, 2, 9, 20, 20, 225, 90);
                        g.DrawArc(level >= 2 ? p : dim, 5.5f, 12.5f, 13, 13, 225, 90);
                        g.DrawArc(level >= 1 ? p : dim, 9, 16, 6, 6, 225, 90);
                        g.FillEllipse(b, 11, 18, 2, 2);
                        break;
                    case "offline":
                        g.DrawArc(dim, 2, 9, 20, 20, 225, 90);
                        g.DrawArc(dim, 5.5f, 12.5f, 13, 13, 225, 90);
                        g.DrawArc(dim, 9, 16, 6, 6, 225, 90);
                        g.DrawLine(p, 4, 4, 20, 20);
                        break;
                    case "wired":
                        using (var path = Theme.Rounded(new RectangleF(3, 4, 18, 12), 2)) g.DrawPath(p, path);
                        g.DrawLine(p, 12, 16, 12, 20);
                        g.DrawLine(p, 8, 20, 16, 20);
                        break;
                    case "volume":
                        g.DrawPolygon(p, new[] { new PointF(3, 9), new PointF(7, 9), new PointF(12, 5), new PointF(12, 19), new PointF(7, 15), new PointF(3, 15) });
                        if (level < 0)
                        {
                            g.DrawLine(p, 16, 9.5f, 21, 14.5f);
                            g.DrawLine(p, 21, 9.5f, 16, 14.5f);
                            break;
                        }
                        if (level >= 1) g.DrawArc(p, 11.5f, 9, 6, 6, -55, 110);
                        if (level >= 2) g.DrawArc(p, 10.5f, 6, 11, 12, -55, 110);
                        if (level >= 3) g.DrawArc(p, 9.5f, 3, 16, 18, -55, 110);
                        break;
                    case "bluetooth":
                        g.DrawLines(p, new[] { new PointF(6.5f, 7.5f), new PointF(17, 16.5f), new PointF(12, 21), new PointF(12, 3), new PointF(17, 7.5f), new PointF(6.5f, 16.5f) });
                        break;
                    case "sun":
                        g.DrawEllipse(p, 8, 8, 8, 8);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = Math.PI / 4 * i;
                            g.DrawLine(p, (float)(12 + Math.Cos(a) * 7.2), (float)(12 + Math.Sin(a) * 7.2), (float)(12 + Math.Cos(a) * 9.6), (float)(12 + Math.Sin(a) * 9.6));
                        }
                        break;
                    case "gear":
                        g.DrawEllipse(p, 9, 9, 6, 6);
                        g.DrawEllipse(p, 5, 5, 14, 14);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = Math.PI / 4 * i + Math.PI / 8;
                            g.DrawLine(p, (float)(12 + Math.Cos(a) * 7), (float)(12 + Math.Sin(a) * 7), (float)(12 + Math.Cos(a) * 9.6), (float)(12 + Math.Sin(a) * 9.6));
                        }
                        break;
                    case "plug":
                        g.DrawLine(p, 9, 3, 9, 7.5f);
                        g.DrawLine(p, 15, 3, 15, 7.5f);
                        g.DrawLines(p, new[] { new PointF(6, 7.5f), new PointF(18, 7.5f), new PointF(18, 11), new PointF(15, 15.5f), new PointF(9, 15.5f), new PointF(6, 11), new PointF(6, 7.5f) });
                        g.DrawLine(p, 12, 15.5f, 12, 21);
                        break;
                    case "battery":
                        Theme.StrokeRounded(g, color, new RectangleF(2, 7, 18, 10), 2.5f, 1.8f);
                        Theme.FillRounded(g, color, new RectangleF(4.5f, 9.5f, Math.Max(1.5f, 13 * Math.Max(0, Math.Min(100, level)) / 100f), 5), 1);
                        g.DrawLine(p, 22, 10.5f, 22, 13.5f);
                        break;
                    case "bolt":
                        g.FillPolygon(b, new[] { new PointF(13, 2), new PointF(5, 13.5f), new PointF(11, 13.5f), new PointF(10, 22), new PointF(19, 10), new PointF(13, 10) });
                        break;
                    case "chevron":
                        g.DrawLines(p, new[] { new PointF(9.5f, 6), new PointF(15.5f, 12), new PointF(9.5f, 18) });
                        break;
                    case "left":
                        g.DrawLines(p, new[] { new PointF(14.5f, 6), new PointF(8.5f, 12), new PointF(14.5f, 18) });
                        break;
                    case "right":
                        g.DrawLines(p, new[] { new PointF(9.5f, 6), new PointF(15.5f, 12), new PointF(9.5f, 18) });
                        break;
                    case "close":
                        g.DrawLine(p, 7, 7, 17, 17);
                        g.DrawLine(p, 17, 7, 7, 17);
                        break;
                    case "external":
                        g.DrawLines(p, new[] { new PointF(13, 4), new PointF(20, 4), new PointF(20, 11) });
                        g.DrawLine(p, 20, 4, 11, 13);
                        g.DrawLines(p, new[] { new PointF(17, 14), new PointF(17, 20), new PointF(4, 20), new PointF(4, 7), new PointF(10, 7) });
                        break;
                    case "mail":
                        using (var path = Theme.Rounded(new RectangleF(3, 5, 18, 14), 2.5f)) g.DrawPath(p, path);
                        g.DrawLines(p, new[] { new PointF(4, 7), new PointF(12, 13), new PointF(20, 7) });
                        break;
                    case "calendar":
                        using (var path = Theme.Rounded(new RectangleF(3, 5, 18, 16), 2.5f)) g.DrawPath(p, path);
                        g.DrawLine(p, 3, 10, 21, 10);
                        g.DrawLine(p, 8, 3, 8, 7);
                        g.DrawLine(p, 16, 3, 16, 7);
                        break;
                    case "terminal":
                        using (var path = Theme.Rounded(new RectangleF(3, 4, 18, 16), 2.5f)) g.DrawPath(p, path);
                        g.DrawLines(p, new[] { new PointF(7, 9), new PointF(10, 12), new PointF(7, 15) });
                        g.DrawLine(p, 12, 15, 17, 15);
                        break;
                    case "update":
                        g.DrawLine(p, 12, 4, 12, 15);
                        g.DrawLines(p, new[] { new PointF(7.5f, 10.5f), new PointF(12, 15), new PointF(16.5f, 10.5f) });
                        g.DrawLine(p, 5, 20, 19, 20);
                        break;
                }
            }
            g.SmoothingMode = smoothing;
            g.Restore(state);
        }

        public static PointF[] Hexagon(float cx, float cy, float r)
        {
            var points = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI / 3 * i - Math.PI / 2;
                points[i] = new PointF((float)(cx + Math.Cos(a) * r), (float)(cy + Math.Sin(a) * r));
            }
            return points;
        }

        public static int WifiLevel(int signal)
        {
            if (signal < 0) return 3;
            return signal >= 67 ? 3 : signal >= 34 ? 2 : 1;
        }

        public static int VolumeLevel(int volume, bool muted)
        {
            if (muted) return -1;
            if (volume <= 0) return 0;
            return volume < 34 ? 1 : volume < 67 ? 2 : 3;
        }
    }
}