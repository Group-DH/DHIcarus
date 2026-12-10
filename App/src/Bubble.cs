/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace DHIcarus
{
    // A speech bubble or a little code editor that floats above Icarus. Clicks go through it.
    sealed class Bubble : LayeredForm
    {
        static readonly HashSet<string> Keywords = new HashSet<string>
        {
            "while", "if", "for", "int", "def", "return", "import", "throw", "new", "true", "false", "const", "let",
            "func", "SELECT", "FROM", "WHERE", "git", "sudo", "fmt"
        };
        static readonly Color CodeBg = Theme.Page;
        static readonly Color Kw = Theme.Brand;
        static readonly Color Str = Color.FromArgb(126, 226, 184);
        static readonly Color Num = Color.FromArgb(245, 169, 127);
        static readonly Color Fn = Theme.Title;

        readonly Font speechFont = Theme.SemiboldFont(13);
        readonly Font codeFont;
        readonly Font smallFont = Theme.UiFont(11);
        readonly StringFormat mono = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };
        readonly float charW, lineH;
        string text;
        CodeRun code;
        double blink;

        public Bubble()
        {
            Text = "Icarus";
            string family = "Cascadia Mono";
            using (var test = new Font(family, 12)) if (test.Name != family) family = "Consolas";
            codeFont = new Font(family, 12 * Theme.Dpi, FontStyle.Regular, GraphicsUnit.Pixel);
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            {
                charW = g.MeasureString("MMMMMMMMMM", codeFont, 1000, mono).Width / 10f;
                lineH = codeFont.GetHeight(g) * 1.25f;
            }
        }

        protected override int ExtraExStyle { get { return 0x20 | 0x08000000; } }

        public bool Active { get { return text != null || code != null; } }
        public bool Speaking { get { return text != null; } }

        public void Say(string value)
        {
            text = value;
            code = null;
        }

        public void ShowCode(CodeRun run)
        {
            code = run;
            text = null;
        }

        public void Clear()
        {
            text = null;
            code = null;
            if (Visible) Hide();
        }

        public void Place(double anchorX, double headTop, double petLeft, double petRight, Rectangle screen, double dt)
        {
            if (!Active) return;
            blink += dt;
            float s = Theme.Dpi, pad = code != null ? 0 : 10 * s, tail = 8 * s, m = 4 * s;
            SizeF content = code != null ? MeasureCode() : MeasureText();
            float bw = content.Width + pad * 2, bh = content.Height + pad * 2;
            double bx = anchorX - bw / 2, by = headTop - 2 * s - tail - bh;
            bool above = by >= screen.Top;
            if (!above)
            {
                by = Math.Max(screen.Top, Math.Min(screen.Bottom - bh, headTop));
                bx = petRight + 4 * s + bw <= screen.Right ? petRight + 4 * s : petLeft - 4 * s - bw;
            }
            bx = Math.Max(screen.Left, Math.Min(screen.Right - bw, bx));
            int w = (int)Math.Ceiling(bw + m * 2), h = (int)Math.Ceiling(bh + m * 2 + (above ? tail : 0));
            Allocate(w, h);
            var g = Gfx;
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var box = new RectangleF(m, m, bw, bh);
            float tailX = (float)Math.Max(m + 14 * s, Math.Min(m + bw - 14 * s, anchorX - bx + m));
            Color fill = code != null ? CodeBg : Color.White;
            Color edge = code != null ? Theme.Line : Theme.Brand;
            using (var path = Theme.Rounded(box, code != null ? 10 * s : 12 * s))
            {
                if (above)
                {
                    using (var t = new GraphicsPath())
                    {
                        t.AddPolygon(new[] { new PointF(tailX - 7 * s, box.Bottom - 1), new PointF(tailX, box.Bottom + tail), new PointF(tailX + 7 * s, box.Bottom - 1) });
                        using (var region = new Region(path))
                        {
                            region.Union(t);
                            using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                            {
                                g.TranslateTransform(0, 1.5f * s);
                                g.FillRegion(shadow, region);
                                g.ResetTransform();
                            }
                            using (var b = new SolidBrush(fill)) g.FillRegion(b, region);
                        }
                        using (var p = new Pen(edge, 1.5f * s)) g.DrawPath(p, path);
                        using (var b = new SolidBrush(fill)) g.FillPolygon(b, new[] { new PointF(tailX - 6 * s, box.Bottom - 2 * s), new PointF(tailX, box.Bottom + tail - 1.5f * s), new PointF(tailX + 6 * s, box.Bottom - 2 * s) });
                        using (var p = new Pen(edge, 1.5f * s) { LineJoin = LineJoin.Round })
                            g.DrawLines(p, new[] { new PointF(tailX - 7 * s, box.Bottom), new PointF(tailX, box.Bottom + tail), new PointF(tailX + 7 * s, box.Bottom) });
                    }
                }
                else
                {
                    using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                    {
                        g.TranslateTransform(0, 1.5f * s);
                        g.FillPath(shadow, path);
                        g.ResetTransform();
                    }
                    using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                    using (var p = new Pen(edge, 1.5f * s)) g.DrawPath(p, path);
                }
            }
            if (code != null) DrawCode(g, box);
            else
                using (var b = new SolidBrush(Color.FromArgb(12, 14, 17)))
                    g.DrawString(text, speechFont, b, new RectangleF(box.X + pad, box.Y + pad, content.Width + 2, content.Height + 2));
            if (!Visible) Show();
            Blit((int)Math.Round(bx - m), (int)Math.Round(by - m));
        }

        SizeF MeasureText()
        {
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var size = g.MeasureString(text, speechFont, (int)(230 * Theme.Dpi));
                return new SizeF((float)Math.Ceiling(size.Width), (float)Math.Ceiling(size.Height));
            }
        }

        SizeF MeasureCode()
        {
            float s = Theme.Dpi;
            int cols = Math.Max(code.Snippet.Result.Length + 3, code.Snippet.File.Length + 8);
            foreach (var line in code.Snippet.Lines) cols = Math.Max(cols, Lines.Personal(line).Length + 1);
            float width = Math.Max(150 * s, cols * charW + 24 * s);
            float height = 28 * s + (code.Snippet.Lines.Length + 2) * lineH + 12 * s;
            return new SizeF((float)Math.Ceiling(width), (float)Math.Ceiling(height));
        }

        void DrawCode(Graphics g, RectangleF box)
        {
            float s = Theme.Dpi;
            float bar = 28 * s;
            using (var p = new Pen(Theme.LineSoft, 1 * s)) g.DrawLine(p, box.X + 1, box.Y + bar, box.Right - 1, box.Y + bar);
            Color[] dots = { Theme.Danger, Color.FromArgb(245, 194, 107), Theme.Success };
            for (int i = 0; i < 3; i++)
                using (var b = new SolidBrush(dots[i])) g.FillEllipse(b, box.X + (12 + i * 14) * s, box.Y + 10 * s, 8 * s, 8 * s);
            using (var b = new SolidBrush(Theme.Muted)) g.DrawString(code.Snippet.File, smallFont, b, box.X + 58 * s, box.Y + 6.5f * s);

            float left = box.X + 12 * s, top = box.Y + bar + 8 * s;
            string typed = code.Text.Substring(0, Math.Min(code.Text.Length, (int)code.Typed));
            string[] lines = typed.Split('\n');
            for (int i = 0; i < lines.Length; i++) DrawLine(g, lines[i], left, top + i * lineH);
            bool caret = code.Running < 0 && (!code.Typing ? blink % 1.0 < 0.55 : true);
            if (caret)
            {
                string last = lines[lines.Length - 1];
                using (var b = new SolidBrush(Theme.Brand))
                    g.FillRectangle(b, left + last.Length * charW + 1 * s, top + (lines.Length - 1) * lineH + 2 * s, 2 * s, lineH - 4 * s);
            }
            if (code.Running >= 0)
            {
                float y = top + (code.Snippet.Lines.Length + 0.6f) * lineH;
                if (!code.ShowResult)
                {
                    string dots3 = new string('.', 1 + (int)(code.Running * 6) % 3);
                    using (var b = new SolidBrush(Theme.Muted)) g.DrawString("uitvoeren" + dots3, codeFont, b, left, y, mono);
                }
                else
                {
                    Color c = code.Snippet.Failed ? Theme.Danger : Theme.Success;
                    Icons.Draw(g, code.Snippet.Failed ? "close" : "check", new RectangleF(left - 2 * s, y - 1 * s, lineH, lineH), c);
                    using (var b = new SolidBrush(c)) g.DrawString(Lines.Personal(code.Snippet.Result), codeFont, b, left + lineH + 2 * s, y, mono);
                }
            }
        }

        // Simple syntax colouring: keywords, strings, numbers and function names.
        void DrawLine(Graphics g, string line, float left, float y)
        {
            int i = 0;
            while (i < line.Length)
            {
                char c = line[i];
                int start = i;
                Color color = Theme.Text;
                if (c == '"' || c == '\'')
                {
                    i++;
                    while (i < line.Length && line[i] != c) i++;
                    i = Math.Min(line.Length, i + 1);
                    color = Str;
                }
                else if (char.IsDigit(c) || (c == '#' && i + 1 < line.Length && Uri.IsHexDigit(line[i + 1])))
                {
                    i++;
                    while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '.' || line[i] == '%')) i++;
                    color = Num;
                }
                else if (char.IsLetter(c) || c == '_')
                {
                    while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
                    string word = line.Substring(start, i - start);
                    if (Keywords.Contains(word)) color = Kw;
                    else if (i < line.Length && line[i] == '(') color = Fn;
                }
                else if (c == '$' && i == 0)
                {
                    i++;
                    color = Theme.Success;
                }
                else
                {
                    i++;
                    color = Theme.Muted;
                }
                using (var b = new SolidBrush(color))
                    g.DrawString(line.Substring(start, i - start), codeFont, b, left + start * charW, y, mono);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                speechFont.Dispose();
                codeFont.Dispose();
                smallFont.Dispose();
                mono.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}