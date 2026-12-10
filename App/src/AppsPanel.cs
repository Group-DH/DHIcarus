/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class AppsPanel : LayeredForm
    {
        sealed class Tile
        {
            public DhApp App;
            public RectangleF Box;
            public double Hover, Done = -9, Failed = -9;
            public int Progress = -2;
            public bool Waiting;
            public string Error;
            public bool Busy { get { return Progress > -2; } }
        }

        readonly Tile[] tiles;
        readonly Action<string> selfUpdate;
        readonly Font caption = Theme.SemiboldFont(12.5f);
        readonly Font small = Theme.UiFont(12);
        readonly float s = Theme.Dpi;
        Pet pet;
        Tile hot;
        Task queue = Task.FromResult(true);
        double t, shownAt, lastInside, appear;
        bool closing;

        public AppsPanel(Action<string> selfUpdate)
        {
            this.selfUpdate = selfUpdate;
            Text = "DH apps";
            Cursor = DhCursors.Pointer;
            tiles = new Tile[Apps.All.Length];
            for (int i = 0; i < tiles.Length; i++) tiles[i] = new Tile { App = Apps.All[i] };
            float size = 48 * s, gap = 12 * s, pad = 14 * s;
            for (int i = 0; i < tiles.Length; i++) tiles[i].Box = new RectangleF(pad + 6 * s + i * (size + gap), pad + 4 * s, size, size);
            Allocate((int)(pad * 2 + 12 * s + tiles.Length * size + (tiles.Length - 1) * gap), (int)(pad + 4 * s + size + 40 * s + 10 * s));
        }

        public Pet Pet { get { return pet; } }
        public bool Open { get { return Visible && !closing; } }
        public bool Busy { get { return Array.Exists(tiles, x => x.Busy); } }

        public void ShowFor(Pet owner)
        {
            if (Busy && Visible && pet != null && pet != owner && !pet.IsDisposed && !pet.Hidden) return;
            if (pet != null && pet != owner && !pet.IsDisposed) pet.Attend(false);
            pet = owner;
            pet.Attend(true);
            closing = false;
            appear = 0;
            shownAt = lastInside = t;
            foreach (var tile in tiles) Apps.Detect(tile.App);
            Refresh(false);
            if (!Visible) Show();
            Step(0);
        }

        public void Dismiss()
        {
            if (!Visible || closing || Busy) return;
            closing = true;
        }

        async void Refresh(bool fresh)
        {
            foreach (var tile in tiles)
            {
                await Apps.LatestAsync(tile.App, fresh);
                if (IsDisposed) return;
            }
        }

        public void Step(double dt)
        {
            if (!Visible || pet == null) return;
            t += dt;
            if (pet.IsDisposed || pet.Hidden || (pet.Dragged && !Busy)) { closing = true; appear = 0; }
            appear = closing ? Math.Max(0, appear - dt * 7) : Math.Min(1, appear + dt * 6);
            if (closing && appear <= 0)
            {
                Hide();
                if (pet != null && !pet.IsDisposed) pet.Attend(false);
                return;
            }

            var cursor = Cursor.Position;
            var area = Screen.FromPoint(new Point((int)pet.Cx, (int)pet.FootY - 4)).WorkingArea;
            double x = pet.Cx - SurfaceW / 2.0, y = pet.HeadTop - SurfaceH - 2 * s;
            x = Math.Max(area.Left + 4, Math.Min(area.Right - SurfaceW - 4, x));
            y = Math.Max(area.Top + 4, y) + (1 - Ease(appear)) * 10 * s;
            var bounds = new Rectangle((int)x, (int)y, SurfaceW, SurfaceH);
            bool inside = bounds.Contains(cursor) || pet.Rect.Contains(cursor);
            if (inside || Busy) lastInside = t;
            if (!closing && !Busy && Control.MouseButtons != MouseButtons.None && !inside) closing = true;
            if (!closing && !Busy && t - lastInside > 15) closing = true;

            hot = null;
            if (bounds.Contains(cursor))
                foreach (var tile in tiles)
                    if (RectangleF.Inflate(tile.Box, 6 * s, 6 * s).Contains(cursor.X - (float)x, cursor.Y - (float)y)) hot = tile;
            foreach (var tile in tiles) tile.Hover += ((tile == hot ? 1 : 0) - tile.Hover) * Math.Min(1, dt * 14);

            Draw((float)(pet.Cx - x));
            Blit((int)x, (int)y, (byte)(255 * Ease(appear)));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || hot == null || closing) return;
            Act(hot);
        }

        async void Act(Tile tile)
        {
            var app = tile.App;
            if (tile.Busy) return;
            if (app.IsInstalled && !app.UpdateAvailable)
            {
                if (app.Self) { pet.Cheer(); return; }
                try { Process.Start(new ProcessStartInfo(app.Exe) { UseShellExecute = true }); }
                catch (Exception e) { Fail(tile, e.Message); return; }
                pet.Cheer();
                closing = true;
                return;
            }
            bool install = !app.IsInstalled;
            tile.Error = null;
            tile.Progress = -1;
            tile.Waiting = true;
            var previous = queue;
            var turn = new TaskCompletionSource<bool>();
            queue = turn.Task;
            try
            {
                await previous;
                tile.Waiting = false;
                var release = await Apps.LatestAsync(app, true);
                if (release == null) { Fail(tile, app.Error); return; }
                if (!install && !(release.Version > app.Installed)) { tile.Progress = -2; tile.Done = t; return; }
                tile.Progress = 0;
                string file = await Apps.DownloadAsync(release, p => tile.Progress = Math.Max(0, Math.Min(100, p)));
                tile.Progress = -1;
                if (app.Self)
                {
                    turn.TrySetResult(true);
                    while (Array.Exists(tiles, x => x != tile && x.Busy)) await Task.Delay(300);
                    selfUpdate(file);
                    return;
                }
                await Apps.RunAsync(file, "/S --force-run");
                Apps.Detect(app);
                tile.Progress = -2;
                if (app.IsInstalled && app.Installed >= release.Version)
                {
                    tile.Done = t;
                    if (pet != null && !pet.IsDisposed) pet.Cheer();
                }
                else Fail(tile, Settings.T("did not finish", "niet afgerond", "pas terminé", "nicht abgeschlossen"));
            }
            catch (Exception e)
            {
                Fail(tile, e is System.Net.WebException ? Settings.T("no connection", "geen verbinding", "pas de connexion", "keine Verbindung") : e.Message);
            }
            finally
            {
                tile.Waiting = false;
                turn.TrySetResult(true);
            }
        }

        void Fail(Tile tile, string error)
        {
            tile.Progress = -2;
            tile.Error = error;
            tile.Failed = t;
        }

        void Draw(float anchor)
        {
            var g = Gfx;
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float m = 6 * s, tail = 8 * s;
            var box = new RectangleF(m, m, SurfaceW - m * 2, SurfaceH - m * 2 - tail);
            float tx = Math.Max(box.X + 18 * s, Math.Min(box.Right - 18 * s, anchor));
            using (var path = Theme.Rounded(box, 14 * s))
            using (var region = new Region(path))
            {
                using (var t2 = new GraphicsPath())
                {
                    t2.AddPolygon(new[] { new PointF(tx - 8 * s, box.Bottom - 1), new PointF(tx, box.Bottom + tail), new PointF(tx + 8 * s, box.Bottom - 1) });
                    region.Union(t2);
                }
                for (int i = 3; i >= 1; i--)
                    using (var shadow = new SolidBrush(Color.FromArgb(18, 0, 0, 0)))
                    {
                        var st = g.Save();
                        g.TranslateTransform(0, i * 1.2f * s);
                        g.FillRegion(shadow, region);
                        g.Restore(st);
                    }
                using (var b = new SolidBrush(Theme.Page)) g.FillRegion(b, region);
                using (var p = new Pen(Theme.Line, 1 * s)) g.DrawPath(p, path);
                using (var b = new SolidBrush(Theme.Page)) g.FillPolygon(b, new[] { new PointF(tx - 7 * s, box.Bottom - 1.5f * s), new PointF(tx, box.Bottom + tail - 1.2f * s), new PointF(tx + 7 * s, box.Bottom - 1.5f * s) });
                using (var p = new Pen(Theme.Line, 1 * s) { LineJoin = LineJoin.Round })
                    g.DrawLines(p, new[] { new PointF(tx - 8 * s, box.Bottom), new PointF(tx, box.Bottom + tail), new PointF(tx + 8 * s, box.Bottom) });
            }
            foreach (var tile in tiles) DrawTile(g, tile);
            string text = Caption();
            var r = new RectangleF(box.X + 8 * s, tiles[0].Box.Bottom + 9 * s, box.Width - 16 * s, 20 * s);
            using (var f = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (var b = new SolidBrush(CaptionColor()))
                g.DrawString(text, hot != null ? caption : small, b, r, f);
        }

        string Caption()
        {
            var tile = hot;
            if (tile == null)
            {
                int busy = 0, updates = 0;
                foreach (var x in tiles) { if (x.Busy) busy++; else if (x.App.UpdateAvailable) updates++; }
                if (busy > 0) return Settings.T("Working on it…", "Bezig…", "En cours…", "Wird bearbeitet…");
                if (updates > 0) return updates == 1 ? Settings.T("1 update", "1 update", "1 mise à jour", "1 Update") : updates + Settings.T(" updates", " updates", " mises à jour", " Updates");
                return "Group DH apps";
            }
            var app = tile.App;
            string name = app.Name + "  ·  ";
            if (tile.Waiting) return name + Settings.T("Waiting…", "Wachten…", "En attente…", "Wartet…");
            if (tile.Busy) return name + (tile.Progress >= 0 ? tile.Progress + "%" : Settings.T("Installing…", "Installeren…", "Installation…", "Wird installiert…"));
            if (t - tile.Failed < 6 && tile.Error != null) return name + tile.Error;
            if (t - tile.Done < 3) return name + Settings.T("Ready", "Klaar", "Prêt", "Fertig");
            if (app.UpdateAvailable) return name + Settings.T("Update to v", "Bijwerken naar v", "Mettre à jour vers v", "Aktualisieren auf v") + app.Latest.Version;
            if (!app.IsInstalled) return name + Settings.T("Install", "Installeren", "Installer", "Installieren");
            if (app.Self) return name + "v" + app.Installed;
            return name + Settings.T("Open", "Openen", "Ouvrir", "Öffnen");
        }

        Color CaptionColor()
        {
            if (hot == null) return Theme.Muted;
            if (t - hot.Failed < 6 && hot.Error != null) return Theme.Danger;
            if (hot.Busy || hot.App.UpdateAvailable) return Theme.AccentInk;
            return Theme.Text;
        }

        void DrawTile(Graphics g, Tile tile)
        {
            var app = tile.App;
            var b = tile.Box;
            float lift = (float)(Ease(tile.Hover) * 3 * s), grow = (float)(Ease(tile.Hover) * 3 * s);
            var r = new RectangleF(b.X - grow / 2, b.Y - grow / 2 - lift, b.Width + grow, b.Height + grow);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            bool update = app.UpdateAvailable && !tile.Busy;

            if (update)
            {
                for (int i = 0; i < 2; i++)
                {
                    double ph = ((t * 0.8) + i * 0.5) % 1;
                    float spread = (float)(ph * 9 * s);
                    int alpha = (int)(170 * (1 - ph));
                    using (var p = new Pen(Color.FromArgb(alpha, Theme.Brand), 2.2f * s))
                    using (var path = Theme.Rounded(RectangleF.Inflate(r, 2 * s + spread, 2 * s + spread), 13 * s + spread))
                        g.DrawPath(p, path);
                }
            }

            if (app.Logo != null)
            {
                bool faded = !app.IsInstalled || tile.Busy;
                if (faded)
                {
                    var cm = new ColorMatrix(new[]
                    {
                        new[] { 0.33f, 0.33f, 0.33f, 0, 0 },
                        new[] { 0.33f, 0.33f, 0.33f, 0, 0 },
                        new[] { 0.33f, 0.33f, 0.33f, 0, 0 },
                        new[] { 0f, 0, 0, 0.55f, 0 },
                        new[] { 0f, 0, 0, 0, 1 }
                    });
                    if (tile.Busy) cm = new ColorMatrix { Matrix33 = 0.45f };
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(cm);
                        g.DrawImage(app.Logo, Rectangle.Round(r), 0, 0, app.Logo.Width, app.Logo.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                else g.DrawImage(app.Logo, r);
            }

            if (tile.Busy)
            {
                var ring = RectangleF.Inflate(r, -10 * s, -10 * s);
                using (var p = new Pen(Color.FromArgb(70, Theme.Brand), 3.5f * s)) g.DrawEllipse(p, ring);
                using (var p = new Pen(Theme.Brand, 3.5f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (tile.Progress >= 0) g.DrawArc(p, ring, -90, Math.Max(4, 360f * tile.Progress / 100));
                    else g.DrawArc(p, ring, (float)(t * 360 % 360), 90);
                }
            }

            float badge = 18 * s;
            var bb = new RectangleF(r.Right - badge + 5 * s, r.Y - 5 * s, badge, badge);
            if (update)
            {
                bb.Y -= (float)(Math.Abs(Math.Sin(t * 4)) * 3 * s);
                Badge(g, bb, Theme.Brand, "up");
            }
            else if (!tile.Busy && t - tile.Done < 3) Badge(g, bb, Theme.Success, "check");
            else if (!tile.Busy && t - tile.Failed < 6 && tile.Error != null) Badge(g, bb, Theme.Danger, "!");
            else if (!app.IsInstalled && !tile.Busy) Badge(g, bb, Theme.Muted, "plus");
        }

        void Badge(Graphics g, RectangleF r, Color color, string kind)
        {
            using (var b = new SolidBrush(color)) g.FillEllipse(b, r);
            using (var p = new Pen(Theme.Page, 2 * s)) g.DrawEllipse(p, r);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, k = r.Width * 0.22f;
            using (var p = new Pen(Color.White, 1.8f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (kind == "up")
                {
                    g.DrawLine(p, cx, cy + k, cx, cy - k);
                    g.DrawLines(p, new[] { new PointF(cx - k, cy - k * 0.1f), new PointF(cx, cy - k), new PointF(cx + k, cy - k * 0.1f) });
                }
                else if (kind == "check") g.DrawLines(p, new[] { new PointF(cx - k, cy), new PointF(cx - k * 0.25f, cy + k * 0.7f), new PointF(cx + k, cy - k * 0.6f) });
                else if (kind == "plus")
                {
                    g.DrawLine(p, cx - k, cy, cx + k, cy);
                    g.DrawLine(p, cx, cy - k, cx, cy + k);
                }
                else
                {
                    g.DrawLine(p, cx, cy - k, cx, cy + k * 0.2f);
                    g.FillEllipse(Brushes.White, cx - 1.2f * s, cy + k * 0.6f, 2.4f * s, 2.4f * s);
                }
            }
        }

        static double Ease(double p)
        {
            return 1 - Math.Pow(1 - Math.Max(0, Math.Min(1, p)), 3);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                caption.Dispose();
                small.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}