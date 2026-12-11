/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DHIcarus
{
    static class Theme
    {
        public static readonly Color Brand = Color.FromArgb(79, 148, 240);
        public static Color Text, Muted, Title, Accent, AccentInk, AccentHover, Success, Danger;
        public static Color Page, Surface, Surface2, Line, LineSoft, Hover, Tint, Chrome;
        public static Color CodeString, CodeNumber;
        public static bool Dark;

        static Theme()
        {
            Apply();
        }

        public static void Apply()
        {
            Dark = Settings.Theme == "dark" || (Settings.Theme == "system" && SystemDark());
            var gray = Color.FromArgb(128, 128, 128);
            if (Dark)
            {
                Text = Color.FromArgb(237, 239, 242);
                Muted = Color.FromArgb(163, 173, 184);
                Title = Color.FromArgb(134, 182, 255);
                Accent = Color.FromArgb(15, 84, 174);
                AccentInk = Color.FromArgb(134, 182, 255);
                Success = Color.FromArgb(27, 175, 122);
                Danger = Color.FromArgb(248, 113, 113);
                Page = Color.FromArgb(13, 16, 22);
                Chrome = Color.FromArgb(6, 7, 9);
                Surface = Color.FromArgb(20, 25, 36);
                Surface2 = Color.FromArgb(26, 32, 48);
                Line = Mix(Page, gray, 0.22);
                LineSoft = Mix(Page, gray, 0.13);
                Hover = Mix(Page, gray, 0.12);
                Tint = Mix(Page, Accent, 0.22);
                CodeString = Color.FromArgb(126, 226, 184);
                CodeNumber = Color.FromArgb(245, 169, 127);
            }
            else
            {
                Text = Color.FromArgb(12, 14, 17);
                Muted = Color.FromArgb(79, 90, 102);
                Title = Color.FromArgb(79, 148, 240);
                Accent = Color.FromArgb(79, 148, 240);
                AccentInk = Color.FromArgb(15, 84, 174);
                Success = Color.FromArgb(25, 140, 98);
                Danger = Color.FromArgb(231, 76, 60);
                Page = Color.FromArgb(246, 247, 249);
                Chrome = Color.FromArgb(238, 241, 245);
                Surface = Color.White;
                Surface2 = Color.FromArgb(238, 241, 245);
                Line = Mix(Page, gray, 0.2);
                LineSoft = Mix(Page, gray, 0.13);
                Hover = Mix(Page, gray, 0.09);
                Tint = Mix(Page, Accent, 0.12);
                CodeString = Color.FromArgb(19, 121, 91);
                CodeNumber = Color.FromArgb(180, 83, 9);
            }
            AccentHover = Mix(Accent, Color.White, 0.12);
        }

        static bool SystemDark()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch { return false; }
        }

        public static float Dpi = 1;

        public static int S(double value)
        {
            return (int)Math.Round(value * Dpi);
        }

        public static Color Mix(Color a, Color b, double amount)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * amount),
                (int)(a.G + (b.G - a.G) * amount),
                (int)(a.B + (b.B - a.B) * amount));
        }

        public static Font UiFont(float px, FontStyle style = FontStyle.Regular)
        {
            return new Font("Segoe UI", px * Dpi, style, GraphicsUnit.Pixel);
        }

        public static Font SemiboldFont(float px)
        {
            try { return new Font("Segoe UI Semibold", px * Dpi, FontStyle.Regular, GraphicsUnit.Pixel); }
            catch { return UiFont(px, FontStyle.Bold); }
        }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Color color, RectangleF r, float radius)
        {
            using (var path = Rounded(r, radius))
            using (var b = new SolidBrush(color))
                g.FillPath(b, path);
        }

        public static void StrokeRounded(Graphics g, Color color, RectangleF r, float radius, float width)
        {
            using (var path = Rounded(r, radius))
            using (var p = new Pen(color, width))
                g.DrawPath(p, path);
        }

        public static void StyleWindow(IntPtr handle)
        {
            try
            {
                int on = Dark ? 1 : 0;
                Native.DwmSetWindowAttribute(handle, 20, ref on, 4);
                int round = 2;
                Native.DwmSetWindowAttribute(handle, 33, ref round, 4);
            }
            catch { }
        }

        public static void RoundCorners(IntPtr handle, bool small)
        {
            try
            {
                int round = small ? 3 : 2;
                Native.DwmSetWindowAttribute(handle, 33, ref round, 4);
            }
            catch { }
        }
    }

    static class Icons
    {
        public static void Draw(Graphics g, string name, RectangleF box, Color color)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (var p = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(color))
            {
                switch (name)
                {
                    case "plus":
                        g.DrawLine(p, 12, 5, 12, 19);
                        g.DrawLine(p, 5, 12, 19, 12);
                        break;
                    case "size":
                        g.DrawLines(p, new[] { new PointF(14, 4.5f), new PointF(19.5f, 4.5f), new PointF(19.5f, 10) });
                        g.DrawLines(p, new[] { new PointF(10, 19.5f), new PointF(4.5f, 19.5f), new PointF(4.5f, 14) });
                        g.DrawLine(p, 19.5f, 4.5f, 13.5f, 10.5f);
                        g.DrawLine(p, 4.5f, 19.5f, 10.5f, 13.5f);
                        break;
                    case "moon":
                        using (var path = new GraphicsPath())
                        {
                            path.AddArc(4, 4, 16, 16, 11.98f, 246f);
                            path.AddArc(9.5f, 0.5f, 14, 14, 208.4f, -146.8f);
                            path.CloseFigure();
                            g.DrawPath(p, path);
                        }
                        break;
                    case "sun":
                        g.DrawEllipse(p, 8, 8, 8, 8);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(p, (float)(12 + Math.Cos(a) * 7), (float)(12 + Math.Sin(a) * 7), (float)(12 + Math.Cos(a) * 9.5), (float)(12 + Math.Sin(a) * 9.5));
                        }
                        break;
                    case "apps":
                        Theme.StrokeRounded(g, color, new RectangleF(4, 4, 6.5f, 6.5f), 1.5f, 1.7f);
                        Theme.StrokeRounded(g, color, new RectangleF(13.5f, 4, 6.5f, 6.5f), 1.5f, 1.7f);
                        Theme.StrokeRounded(g, color, new RectangleF(4, 13.5f, 6.5f, 6.5f), 1.5f, 1.7f);
                        Theme.StrokeRounded(g, color, new RectangleF(13.5f, 13.5f, 6.5f, 6.5f), 1.5f, 1.7f);
                        break;
                    case "code":
                        Theme.StrokeRounded(g, color, new RectangleF(3, 4.5f, 18, 15), 2.5f, 1.7f);
                        g.DrawLines(p, new[] { new PointF(7, 9.5f), new PointF(10, 12), new PointF(7, 14.5f) });
                        g.DrawLine(p, 12.5f, 15, 16.5f, 15);
                        break;
                    case "chat":
                        using (var path = Theme.Rounded(new RectangleF(3.5f, 4.5f, 17, 12), 3))
                            g.DrawPath(p, path);
                        g.DrawLines(p, new[] { new PointF(8, 16.5f), new PointF(7.5f, 20), new PointF(11.5f, 16.5f) });
                        break;
                    case "climb":
                        Theme.StrokeRounded(g, color, new RectangleF(3, 9, 18, 11), 2, 1.7f);
                        g.DrawLine(p, 3, 12.5f, 21, 12.5f);
                        g.DrawLines(p, new[] { new PointF(9, 6.5f), new PointF(12, 3.5f), new PointF(15, 6.5f) });
                        break;
                    case "power":
                        g.DrawArc(p, 5, 5.5f, 14, 14, -60, 300);
                        g.DrawLine(p, 12, 3.5f, 12, 11);
                        break;
                    case "close":
                        g.DrawLine(p, 6.5f, 6.5f, 17.5f, 17.5f);
                        g.DrawLine(p, 17.5f, 6.5f, 6.5f, 17.5f);
                        break;
                    case "check":
                        g.DrawLines(p, new[] { new PointF(5, 12.5f), new PointF(10, 17.5f), new PointF(19, 7) });
                        break;
                    case "arrow":
                        g.DrawLines(p, new[] { new PointF(9.5f, 6), new PointF(15.5f, 12), new PointF(9.5f, 18) });
                        break;
                    case "user":
                        g.DrawEllipse(p, 8.4f, 5.4f, 7.2f, 7.2f);
                        g.DrawBezier(p, 5, 19.5f, 6, 16, 8.8f, 14.5f, 12, 14.5f);
                        g.DrawBezier(p, 12, 14.5f, 15.2f, 14.5f, 18, 16, 19, 19.5f);
                        break;
                    case "screen":
                        Theme.StrokeRounded(g, color, new RectangleF(3, 4.5f, 18, 12), 2, 1.7f);
                        g.DrawLine(p, 12, 16.5f, 12, 19.5f);
                        g.DrawLine(p, 8, 19.5f, 16, 19.5f);
                        break;
                    case "screens":
                        Theme.StrokeRounded(g, color, new RectangleF(2.5f, 8.5f, 13, 9), 1.5f, 1.7f);
                        g.DrawLine(p, 9, 17.5f, 9, 20);
                        g.DrawLine(p, 6, 20, 12, 20);
                        g.DrawLines(p, new[] { new PointF(8.5f, 6), new PointF(8.5f, 4), new PointF(21.5f, 4), new PointF(21.5f, 13), new PointF(18, 13) });
                        break;
                    case "hex":
                        var hex = new PointF[6];
                        for (int i = 0; i < 6; i++)
                        {
                            double a = Math.PI / 3 * i - Math.PI / 2;
                            hex[i] = new PointF((float)(12 + Math.Cos(a) * 8), (float)(12 + Math.Sin(a) * 8));
                        }
                        g.DrawPolygon(p, hex);
                        break;
                }
            }
            g.Restore(state);
        }
    }
}