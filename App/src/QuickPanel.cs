/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace DHIcarus
{
    sealed class QuickPanel : Flyout
    {
        const int W = 360, Pad = 16, Gap = 10, TileH = 52, LabelH = 36, Row = 40;

        bool? wifi, bluetooth, night;
        bool radiosKnown, radioBusy, muted;
        string ssid;
        int signal = -1, volume = -1, brightness = -2;
        NetKind net;
        PowerStatus power;
        string dragging;
        Rectangle brightTrack, volumeTrack, brightRow, volumeRow;

        public event Action VolumeChanged;

        public QuickPanel() : base("quick")
        {
            AccessibleName = Settings.T("Quick settings", "Snelle instellingen", "Paramètres rapides", "Schnelleinstellungen");
            night = Hardware.NightLight();
            net = Hardware.Network();
            power = Hardware.Power;
            volume = Hardware.Volume(out muted);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var states = Hardware.Radios(null, false);
                Later(() => ApplyRadios(states));
            });
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string name;
                int strength;
                Hardware.Wifi(out name, out strength);
                int level = Hardware.Brightness();
                Later(() =>
                {
                    ssid = name;
                    signal = strength;
                    brightness = level;
                    Invalidate();
                });
            });
        }

        void ApplyRadios(Dictionary<string, bool> states)
        {
            bool value;
            radiosKnown = true;
            radioBusy = false;
            wifi = states.TryGetValue("WiFi", out value) ? value : (bool?)null;
            bluetooth = states.TryGetValue("Bluetooth", out value) ? value : (bool?)null;
            net = Hardware.Network();
            Invalidate();
        }

        protected override int Measure()
        {
            int h = Pad + TileH + 6 + LabelH + 14 + Row + 4 + Row + 12 + 1 + 52;
            ClientSize = new Size(S(W), S(h));
            return ClientSize.Height;
        }

        static string On(bool on)
        {
            return on ? Settings.T("On", "Aan", "Activé", "Ein") : Settings.T("Off", "Uit", "Désactivé", "Aus");
        }

        protected override void Draw(Graphics g)
        {
            int x = S(Pad), y = S(Pad), inner = ClientSize.Width - S(Pad) * 2;
            int tile = (inner - S(Gap) * 2) / 3;
            string wifiSub = !radiosKnown ? "…" : wifi == null ? Settings.T("Unavailable", "Niet beschikbaar", "Indisponible", "Nicht verfügbar") : wifi == false ? On(false) : ssid ?? (net == NetKind.Wired ? "Ethernet" : Settings.T("Not connected", "Niet verbonden", "Non connecté", "Nicht verbunden"));
            Tile(g, new Rectangle(x, y, tile, S(TileH)), "wifi", wifi == null ? "offline" : "wifi", Glyphs.WifiLevel(signal), "Wi-Fi", wifiSub, wifi == true, wifi != null && !radioBusy, ToggleWifi, () => Hardware.Open("ms-availablenetworks:"));
            string btSub = !radiosKnown ? "…" : bluetooth == null ? Settings.T("Unavailable", "Niet beschikbaar", "Indisponible", "Nicht verfügbar") : On(bluetooth == true);
            Tile(g, new Rectangle(x + tile + S(Gap), y, tile, S(TileH)), "bt", "bluetooth", 3, "Bluetooth", btSub, bluetooth == true, bluetooth != null && !radioBusy, ToggleBluetooth, () => Hardware.Open("ms-settings:bluetooth"));
            string nightSub = night == null ? Settings.T("Settings", "Instellingen", "Paramètres", "Einstellungen") : On(night == true);
            Tile(g, new Rectangle(x + (tile + S(Gap)) * 2, y, inner - (tile + S(Gap)) * 2, S(TileH)), "night", "night", 3, Settings.T("Night light", "Nachtlampje", "Éclairage nocturne", "Nachtmodus"), nightSub, night == true, true, ToggleNight, () => Hardware.Open("ms-settings:nightlight"));
            y += S(TileH + 6 + LabelH + 14);

            brightRow = new Rectangle(x, y, inner, S(Row));
            string brightLabel = brightness == -2 ? "…" : brightness < 0 ? "" : brightness + "%";
            brightTrack = SliderRow(g, brightRow, "sun", "bright-icon", null, brightness, brightLabel, brightness >= 0);
            if (brightness == -1)
                Write(g, Settings.T("Not supported on this screen", "Niet ondersteund op dit scherm", "Non pris en charge sur cet écran", "Auf diesem Bildschirm nicht unterstützt"), SmallFont, Theme.Muted, new Rectangle(brightTrack.X, brightRow.Y, brightTrack.Width, brightRow.Height));
            y += S(Row + 4);

            volumeRow = new Rectangle(x, y, inner, S(Row));
            volumeTrack = SliderRow(g, volumeRow, "volume", "mute", ToggleMute, volume, volume < 0 ? "" : volume + "%", volume >= 0);
            y += S(Row + 12);

            Divider(g, y);
            y += 1;
            var foot = new Rectangle(x, y, inner, S(52));
            int glyph = S(20);
            var iconBox = new RectangleF(foot.X, foot.Y + (foot.Height - glyph) / 2f, glyph, glyph);
            string status;
            if (Hardware.HasBattery(power))
            {
                int percent = (int)Math.Round(power.BatteryLifePercent * 100);
                bool charging = (power.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0 || power.PowerLineStatus == PowerLineStatus.Online;
                Glyphs.Draw(g, "battery", iconBox, percent <= 15 && !charging ? Theme.Danger : Theme.Text, percent);
                status = percent + "%" + (charging ? " · " + Settings.T("charging", "wordt opgeladen", "en charge", "wird geladen") : "");
                if (power.BatteryLifeRemaining > 0 && !charging)
                {
                    var left = TimeSpan.FromSeconds(power.BatteryLifeRemaining);
                    status += " · " + (int)left.TotalHours + ":" + left.Minutes.ToString("00");
                }
            }
            else
            {
                Glyphs.Draw(g, "plug", iconBox, Theme.Text);
                status = Settings.T("Plugged in", "Netvoeding", "Sur secteur", "Netzbetrieb");
            }
            Write(g, status, SmallFont, Theme.Text, new Rectangle(foot.X + glyph + S(10), foot.Y, foot.Width - glyph - S(60), foot.Height));
            IconButton(g, new Rectangle(foot.Right - S(36), foot.Y + (foot.Height - S(36)) / 2, S(36), S(36)), "settings", "gear", () => { Close(); Hardware.Open("ms-settings:"); });
        }

        void Tile(Graphics g, Rectangle r, string id, string glyph, int level, string name, string sub, bool on, bool enabled, Action toggle, Action more)
        {
            int split = S(30);
            var main = new Rectangle(r.X, r.Y, r.Width - split, r.Height);
            var side = new Rectangle(r.Right - split, r.Y, split, r.Height);
            Color fill = on ? (IsHot(id) ? Theme.AccentHover : Theme.Accent) : IsHot(id) || IsHot(id + "-more") ? CardHover : CardColor;
            if (on && IsHot(id + "-more")) fill = Theme.AccentHover;
            Theme.FillRounded(g, fill, r, S(8));
            if (!on) Theme.StrokeRounded(g, Theme.LineSoft, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), S(8), 1);
            Color ink = on ? Color.White : enabled ? Theme.Text : Color.FromArgb(110, Theme.Muted);
            int size = S(22);
            Glyphs.Draw(g, glyph, new RectangleF(main.X + (main.Width - size) / 2f, main.Y + (main.Height - size) / 2f, size, size), ink, level);
            using (var p = new Pen(on ? Color.FromArgb(70, 255, 255, 255) : Theme.LineSoft, 1)) g.DrawLine(p, side.X, side.Y + S(12), side.X, side.Bottom - S(12));
            int chevron = S(14);
            Glyphs.Draw(g, "chevron", new RectangleF(side.X + (side.Width - chevron) / 2f, side.Y + (side.Height - chevron) / 2f, chevron, chevron), on ? Color.White : Theme.Muted);
            Write(g, name, BoldFont, Theme.Text, new Rectangle(r.X, r.Bottom + S(6), r.Width, S(18)), TextFormatFlags.HorizontalCenter);
            Write(g, sub, TinyFont, Theme.Muted, new Rectangle(r.X, r.Bottom + S(24), r.Width, S(16)), TextFormatFlags.HorizontalCenter);
            AddZone(main, id, enabled ? toggle : more);
            AddZone(side, id + "-more", () => { Close(); more(); });
        }

        Rectangle SliderRow(Graphics g, Rectangle row, string glyph, string id, Action click, int value, string label, bool enabled)
        {
            var button = new Rectangle(row.X, row.Y + (row.Height - S(36)) / 2, S(36), S(36));
            if (click != null && IsHot(id)) Theme.FillRounded(g, Theme.Hover, button, S(6));
            int size = S(20);
            int level = glyph == "volume" ? Glyphs.VolumeLevel(volume, muted) : 3;
            Glyphs.Draw(g, glyph, new RectangleF(button.X + (button.Width - size) / 2f, button.Y + (button.Height - size) / 2f, size, size), Theme.Text, level);
            if (click != null) AddZone(button, id, click);
            var track = new Rectangle(button.Right + S(10), row.Y, row.Width - button.Width - S(10) - S(48), row.Height);
            Write(g, label, SmallFont, Theme.Muted, new Rectangle(track.Right + S(8), row.Y, S(40), row.Height), TextFormatFlags.Right);
            if (!enabled) return track;
            float mid = track.Y + track.Height / 2f, h = S(4);
            float fraction = Math.Max(0, Math.Min(100, value)) / 100f;
            float knob = track.X + S(9) + (track.Width - S(18)) * fraction;
            bool dim = glyph == "volume" && muted;
            Theme.FillRounded(g, Theme.Dark ? Color.FromArgb(60, 68, 86) : Color.FromArgb(205, 211, 220), new RectangleF(track.X + S(9), mid - h / 2, track.Width - S(18), h), h / 2);
            Theme.FillRounded(g, dim ? Theme.Muted : Theme.Accent, new RectangleF(track.X + S(9), mid - h / 2, knob - track.X - S(9), h), h / 2);
            float outer = S(18), core = IsHot(id + "-track") || dragging == id ? S(11) : S(8);
            using (var b = new SolidBrush(Theme.Dark ? Color.FromArgb(45, 52, 68) : Color.White)) g.FillEllipse(b, knob - outer / 2, mid - outer / 2, outer, outer);
            using (var p = new Pen(Theme.LineSoft, 1)) g.DrawEllipse(p, knob - outer / 2, mid - outer / 2, outer, outer);
            using (var b = new SolidBrush(dim ? Theme.Muted : Theme.Accent)) g.FillEllipse(b, knob - core / 2, mid - core / 2, core, core);
            AddZone(track, id + "-track", null);
            return track;
        }

        int ValueAt(Rectangle track, int x)
        {
            float usable = Math.Max(1, track.Width - S(18));
            return (int)Math.Round(Math.Max(0, Math.Min(1, (x - track.X - S(9)) / usable)) * 100);
        }

        void SetLevel(string which, int value)
        {
            value = Math.Max(0, Math.Min(100, value));
            if (which == "bright-icon")
            {
                if (brightness < 0 || value == brightness) return;
                brightness = value;
                Hardware.SetBrightness(value);
            }
            else
            {
                if (volume < 0) return;
                if (value == volume && !muted) return;
                volume = value;
                Hardware.SetVolume(value);
                if (value > 0) muted = false;
                if (VolumeChanged != null) VolumeChanged();
            }
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (brightness >= 0 && brightTrack.Contains(e.Location)) dragging = "bright-icon";
            else if (volume >= 0 && volumeTrack.Contains(e.Location)) dragging = "mute";
            else return;
            SetLevel(dragging, ValueAt(dragging == "mute" ? volumeTrack : brightTrack, e.X));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging != null)
            {
                SetLevel(dragging, ValueAt(dragging == "mute" ? volumeTrack : brightTrack, e.X));
                return;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging != null)
            {
                dragging = null;
                Invalidate();
                return;
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int step = e.Delta > 0 ? 1 : -1;
            if (brightRow.Contains(e.Location) && brightness >= 0) SetLevel("bright-icon", brightness + step * 5);
            else if (volume >= 0) SetLevel("mute", volume + step * 2);
        }

        void ToggleMute()
        {
            if (volume < 0) return;
            muted = !muted;
            Hardware.SetMute(muted);
            if (VolumeChanged != null) VolumeChanged();
            Invalidate();
        }

        void ToggleRadio(string kind, bool on)
        {
            radioBusy = true;
            Invalidate();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var states = Hardware.Radios(kind, on);
                Later(() =>
                {
                    ApplyRadios(states);
                    if (kind == "WiFi" && on)
                    {
                        ssid = null;
                        ThreadPool.QueueUserWorkItem(__ =>
                        {
                            Thread.Sleep(4000);
                            string name;
                            int strength;
                            Hardware.Wifi(out name, out strength);
                            Later(() => { ssid = name; signal = strength; net = Hardware.Network(); Invalidate(); });
                        });
                    }
                });
            });
        }

        void ToggleWifi()
        {
            if (wifi == null || radioBusy) return;
            wifi = !wifi.Value;
            if (wifi == false) ssid = null;
            ToggleRadio("WiFi", wifi.Value);
        }

        void ToggleBluetooth()
        {
            if (bluetooth == null || radioBusy) return;
            bluetooth = !bluetooth.Value;
            ToggleRadio("Bluetooth", bluetooth.Value);
        }

        void ToggleNight()
        {
            bool target = night != true;
            if (night != null && Hardware.SetNightLight(target))
            {
                night = target;
                Invalidate();
                return;
            }
            Close();
            Hardware.Open("ms-settings:nightlight");
        }
    }
}