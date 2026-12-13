/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DHIcarus
{
    sealed class SocialTarget
    {
        public IntPtr Hwnd;
        public string Site;
        public bool Browser;
        public AutomationElement Button;
        public int Dx, Dy;
        public bool FromRight;
    }

    static class Social
    {
        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "chromium", "librewolf", "waterfox", "zen", "floorp", "thorium", "iexplore"
        };
        static readonly string[] Names = { "Facebook", "Instagram", "TikTok", "X", "Twitter", "Reddit", "Snapchat", "Pinterest", "Threads", "Bluesky", "Tumblr" };
        static readonly Regex Parts = new Regex(@"\s+[-–—/:]\s+|\s*[|•·]\s*");
        static readonly Regex Count = new Regex(@"^\(\d+\+?\)\s*");
        static readonly Regex More = new Regex(@"\s+(and \d+ more pages?|en nog \d+ pagina'?s?|et \d+ autres? pages?|und \d+ weitere Seiten?)", RegexOptions.IgnoreCase);
        static readonly Regex Subreddit = new Regex(@"^r/\w+$", RegexOptions.IgnoreCase);
        static readonly Dictionary<uint, string> processes = new Dictionary<uint, string>();
        static readonly object gate = new object();

        public static string Site(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return null;
            string process = ProcessName(hwnd);
            if (process == null) return null;
            if (Browsers.Contains(process) || process.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)) return FromTitle(Title(hwnd));
            foreach (var name in Names)
                if (name.Length > 1 && process.Equals(name, StringComparison.OrdinalIgnoreCase)) return name == "Twitter" ? "X" : name;
            return null;
        }

        public static string FromTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            foreach (var part in Parts.Split(More.Replace(title, "")))
            {
                string s = Count.Replace(part.Trim(), "");
                if (Subreddit.IsMatch(s)) return "Reddit";
                foreach (var name in Names)
                    if (s.Equals(name, StringComparison.OrdinalIgnoreCase) || s.StartsWith(name + " photos", StringComparison.OrdinalIgnoreCase))
                        return name == "Twitter" ? "X" : name;
            }
            return null;
        }

        static string Title(IntPtr hwnd)
        {
            var text = new StringBuilder(512);
            Native.GetWindowText(hwnd, text, text.Capacity);
            return text.ToString();
        }

        static string ProcessName(IntPtr hwnd)
        {
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0) return null;
            lock (gate)
            {
                string name;
                if (processes.TryGetValue(pid, out name)) return name;
                if (processes.Count > 256) processes.Clear();
                try
                {
                    using (var process = Process.GetProcessById((int)pid)) name = process.ProcessName;
                }
                catch
                {
                    name = null;
                }
                processes[pid] = name;
                return name;
            }
        }

        public static SocialTarget Locate(IntPtr hwnd, string site)
        {
            Rectangle r;
            if (!Surfaces.TryBounds(hwnd, out r)) return null;
            var target = new SocialTarget { Hwnd = hwnd, Site = site, Browser = Browsers.Contains(ProcessName(hwnd) ?? "") };
            if (target.Browser)
            {
                try { FindTab(target, r); } catch { target.Button = null; }
            }
            if (target.Button == null)
            {
                target.FromRight = true;
                target.Dx = (int)(23 * Theme.Dpi);
                target.Dy = (int)(16 * Theme.Dpi);
            }
            return target;
        }

        static void FindTab(SocialTarget target, Rectangle r)
        {
            var tabs = new List<AutomationElement>();
            Collect(AutomationElement.FromHandle(target.Hwnd), tabs, 0);
            AutomationElement pick = null;
            foreach (var tab in tabs)
            {
                if (FromTitle(tab.Current.Name) != target.Site) continue;
                pick = tab;
                object pattern;
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern) && ((SelectionItemPattern)pattern).Current.IsSelected) break;
            }
            if (pick == null) return;
            var buttons = pick.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            if (buttons.Count == 0) return;
            var button = buttons[buttons.Count - 1];
            var b = button.Current.BoundingRectangle;
            if (b.IsEmpty || b.Width <= 0) return;
            target.Button = button;
            target.FromRight = false;
            target.Dx = (int)(b.Left + b.Width / 2) - r.Left;
            target.Dy = (int)(b.Top + b.Height / 2) - r.Top;
        }

        static void Collect(AutomationElement element, List<AutomationElement> tabs, int depth)
        {
            if (depth > 14 || tabs.Count > 300) return;
            var walker = TreeWalker.ControlViewWalker;
            for (var child = walker.GetFirstChild(element); child != null; child = walker.GetNextSibling(child))
            {
                var type = child.Current.ControlType;
                if (type == ControlType.Document) continue;
                if (type == ControlType.TabItem) { tabs.Add(child); continue; }
                Collect(child, tabs, depth + 1);
            }
        }

        public static bool Aim(SocialTarget target, out Point point)
        {
            point = Point.Empty;
            Rectangle r;
            if (target == null || !Surfaces.TryBounds(target.Hwnd, out r)) return false;
            point = new Point(target.FromRight ? r.Right - target.Dx : r.Left + target.Dx, r.Top + target.Dy);
            return true;
        }

        public static bool Close(SocialTarget target)
        {
            if (target == null || Site(target.Hwnd) == null) return false;
            if (target.Button != null)
            {
                try
                {
                    object pattern;
                    if (target.Button.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
                    {
                        ((InvokePattern)pattern).Invoke();
                        return true;
                    }
                }
                catch { }
            }
            if (!target.Browser) return Native.PostMessage(target.Hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
            if (Native.GetForegroundWindow() != target.Hwnd) return false;
            Key(0x11, false);
            Key(0x57, false);
            Key(0x57, true);
            Key(0x11, true);
            return true;
        }

        static void Key(ushort vk, bool up)
        {
            var input = new Native.INPUT { Type = 1 };
            input.U.Key = new Native.KEYBDINPUT { Vk = vk, Flags = up ? 0x2u : 0u };
            Native.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Native.INPUT)));
        }
    }
}