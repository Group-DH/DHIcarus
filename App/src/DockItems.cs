/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace DHIcarus
{
    enum DockKind { Start, App, Trash }

    sealed class DockItem
    {
        public DockKind Kind;
        public string Key, Name, Launch, Target;
        public bool Pinned;
        public DhApp Dh;
        public Image Icon;
        public IntPtr IconWindow;
        public readonly List<IntPtr> Windows = new List<IntPtr>();
        public float Size = 32;
        public RectangleF Box;

        public bool Running { get { return Windows.Count > 0; } }
        public bool IsIcarus { get { return Dh != null && Dh.Self; } }
    }

    static class DockItems
    {
        static readonly uint Pid = (uint)Process.GetCurrentProcess().Id;
        static readonly Dictionary<string, Image> icons = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<uint, string> exes = new Dictionary<uint, string>();
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
            "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow"
        };

        static string PinnedFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); }
        }

        public static List<string> LoadPins()
        {
            if (Settings.DockPins != null) return new List<string>(Settings.DockPins);
            var pins = new List<string>();
            foreach (var app in Apps.All)
            {
                Apps.Detect(app);
                if (app.Exe != null && File.Exists(app.Exe)) pins.Add(app.Exe);
            }
            try
            {
                foreach (var link in Directory.GetFiles(PinnedFolder, "*.lnk").OrderBy(f => File.GetCreationTimeUtc(f)))
                {
                    string target = TargetOf(link);
                    if (target != null && pins.Any(p => Same(TargetOf(p), target))) continue;
                    pins.Add(link);
                }
            }
            catch { }
            SavePins(pins);
            return pins;
        }

        public static void SavePins(List<string> pins)
        {
            Settings.DockPins = pins.ToArray();
            Settings.Save();
        }

        public static bool Same(string a, string b)
        {
            if (a == null || b == null) return false;
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        public static string TargetOf(string path)
        {
            if (path == null) return null;
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return path;
            string target;
            if (targets.TryGetValue(path, out target)) return target;
            target = null;
            try
            {
                var type = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(type);
                object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                target = link.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) as string;
                Marshal.ReleaseComObject(link);
                Marshal.ReleaseComObject(shell);
                if (string.IsNullOrEmpty(target) || !File.Exists(target)) target = null;
            }
            catch { target = null; }
            targets[path] = target;
            return target;
        }

        static DhApp DhFor(string path)
        {
            if (path == null) return null;
            string name = Path.GetFileNameWithoutExtension(path);
            return Apps.All.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        static string NameOf(string path)
        {
            string name;
            if (names.TryGetValue(path, out name)) return name;
            name = Path.GetFileNameWithoutExtension(path);
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string description = FileVersionInfo.GetVersionInfo(path).FileDescription;
                    if (!string.IsNullOrWhiteSpace(description) && description.Length <= 40) name = description.Trim();
                }
                catch { }
            }
            names[path] = name;
            return name;
        }

        static string Title(IntPtr hwnd)
        {
            int length = Native.GetWindowTextLength(hwnd);
            var text = new StringBuilder(Math.Max(1, length + 1));
            Native.GetWindowText(hwnd, text, text.Capacity);
            return text.ToString();
        }

        static string ExeOf(uint pid)
        {
            string exe;
            if (exes.TryGetValue(pid, out exe)) return exe;
            exe = null;
            IntPtr process = Native.OpenProcess(0x1000, false, pid);
            if (process != IntPtr.Zero)
            {
                var text = new StringBuilder(1024);
                int size = text.Capacity;
                if (Native.QueryFullProcessImageName(process, 0, text, ref size)) exe = text.ToString();
                Native.CloseHandle(process);
            }
            if (exes.Count > 400) exes.Clear();
            exes[pid] = exe;
            return exe;
        }

        static bool Listed(IntPtr hwnd, out uint pid)
        {
            pid = 0;
            if (!Native.IsWindowVisible(hwnd) || Native.GetWindow(hwnd, 4) != IntPtr.Zero) return false;
            int ex = Native.GetWindowLong(hwnd, -20);
            if ((ex & 0x40000) == 0 && (ex & (0x80 | 0x08000000)) != 0) return false;
            if (Native.GetWindowTextLength(hwnd) == 0) return false;
            int cloaked;
            if (Native.DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            var name = new StringBuilder(64);
            Native.GetClassName(hwnd, name, name.Capacity);
            if (Skip.Contains(name.ToString())) return false;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return pid != Pid;
        }

        public static List<DockItem> Build(List<string> pins)
        {
            var items = new List<DockItem>();
            foreach (var pin in pins)
            {
                if (!File.Exists(pin)) continue;
                string target = TargetOf(pin);
                var dh = DhFor(target ?? pin);
                items.Add(new DockItem { Kind = DockKind.App, Pinned = true, Launch = pin, Target = target, Key = "pin:" + pin.ToLowerInvariant(), Dh = dh, Name = dh != null ? dh.Name : NameOf(pin) });
            }
            Native.EnumWindows((hwnd, l) =>
            {
                uint pid;
                if (!Listed(hwnd, out pid)) return true;
                string exe = ExeOf(pid);
                bool frame = exe != null && string.Equals(Path.GetFileName(exe), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
                DockItem owner = null;
                if (exe != null && !frame) owner = items.FirstOrDefault(i => i.Target != null && Same(i.Target, exe));
                if (owner == null)
                {
                    string key = frame || exe == null ? "hwnd:" + hwnd.ToInt64() : "exe:" + exe.ToLowerInvariant();
                    owner = items.FirstOrDefault(i => i.Key == key);
                    if (owner == null)
                    {
                        var dh = frame ? null : DhFor(exe);
                        owner = new DockItem { Kind = DockKind.App, Key = key, Target = frame ? null : exe, Launch = frame ? null : exe, Dh = dh, IconWindow = hwnd };
                        owner.Name = dh != null ? dh.Name : frame || exe == null ? Title(hwnd) : NameOf(exe);
                        items.Add(owner);
                    }
                }
                if (owner.IconWindow == IntPtr.Zero) owner.IconWindow = hwnd;
                owner.Windows.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return items;
        }

        public static Image IconOf(DockItem item)
        {
            if (item.Dh != null && item.Dh.Logo != null) return item.Dh.Logo;
            string path = item.Launch ?? item.Target;
            Image image;
            if (path != null)
            {
                if (icons.TryGetValue(path, out image)) return image;
                image = FileIcon(path);
                icons[path] = image;
                if (image != null) return image;
            }
            if (item.IconWindow == IntPtr.Zero) return null;
            string key = "hwnd:" + item.IconWindow.ToInt64();
            if (icons.TryGetValue(key, out image)) return image;
            image = WindowIcon(item.IconWindow);
            if (image != null) icons[key] = image;
            return image;
        }

        static Image FileIcon(string path)
        {
            try
            {
                var info = new Native.SHFILEINFO();
                if (Native.SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x4000) == IntPtr.Zero) return null;
                var iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                IntPtr list;
                if (Native.SHGetImageList(4, ref iid, out list) != 0 || list == IntPtr.Zero) return null;
                IntPtr handle = Native.ImageList_GetIcon(list, info.iIcon, 1);
                if (handle == IntPtr.Zero) return null;
                try
                {
                    using (var icon = System.Drawing.Icon.FromHandle(handle))
                    using (var bitmap = icon.ToBitmap())
                        return Trim(bitmap);
                }
                finally { Native.DestroyIcon(handle); }
            }
            catch { return null; }
        }

        static Image WindowIcon(IntPtr hwnd)
        {
            try
            {
                IntPtr icon;
                Native.SendMessageTimeout(hwnd, 0x7F, new IntPtr(1), IntPtr.Zero, 2, 150, out icon);
                if (icon == IntPtr.Zero) Native.SendMessageTimeout(hwnd, 0x7F, new IntPtr(2), IntPtr.Zero, 2, 150, out icon);
                if (icon == IntPtr.Zero) icon = Native.ClassIcon(hwnd);
                if (icon == IntPtr.Zero) return null;
                using (var bitmap = System.Drawing.Icon.FromHandle(icon).ToBitmap()) return Trim(bitmap);
            }
            catch { return null; }
        }

        static Image Trim(Bitmap source)
        {
            int w = source.Width, h = source.Height, left = w, top = h, right = -1, bottom = -1;
            var data = source.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    for (int x = 0; x < w; x++)
                    {
                        if (row[x * 4 + 3] < 8) continue;
                        if (x < left) left = x;
                        if (x > right) right = x;
                        if (y < top) top = y;
                        if (y > bottom) bottom = y;
                    }
                }
            }
            finally { source.UnlockBits(data); }
            if (right < 0) return null;
            int side = Math.Max(right - left + 1, bottom - top + 1);
            int cx = (left + right + 1) / 2, cy = (top + bottom + 1) / 2;
            var result = new Bitmap(side, side, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(result))
                g.DrawImage(source, new Rectangle(0, 0, side, side), new Rectangle(cx - side / 2, cy - side / 2, side, side), GraphicsUnit.Pixel);
            return result;
        }

        public static void Activate(DockItem item)
        {
            var windows = item.Windows.Where(Native.IsWindow).ToList();
            if (windows.Count == 0) { Start(item); return; }
            IntPtr foreground = Native.GetForegroundWindow();
            int index = windows.IndexOf(foreground);
            if (index >= 0 && windows.Count == 1) { Native.ShowWindow(foreground, 6); return; }
            Focus(index >= 0 ? windows[(index + 1) % windows.Count] : windows[0]);
        }

        static void Focus(IntPtr hwnd)
        {
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, 9);
            Native.SetForegroundWindow(hwnd);
            if (Native.GetForegroundWindow() == hwnd) return;
            Native.keybd_event(0x12, 0, 0, UIntPtr.Zero);
            Native.keybd_event(0x12, 0, 2, UIntPtr.Zero);
            Native.SetForegroundWindow(hwnd);
        }

        public static void Start(DockItem item)
        {
            string path = item.Launch ?? item.Target;
            if (path == null) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(item.Target ?? path) }); }
            catch { }
        }

        public static void CloseAll(DockItem item)
        {
            foreach (var hwnd in item.Windows) Native.PostMessage(hwnd, 0x10, IntPtr.Zero, IntPtr.Zero);
        }

        public static void OpenTrash()
        {
            try { Process.Start("explorer.exe", "shell:RecycleBinFolder"); } catch { }
        }

        public static void Run(string file)
        {
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch { }
        }

        public static void Press(params byte[] keys)
        {
            foreach (var key in keys) Native.keybd_event(key, 0, 0, UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) Native.keybd_event(keys[i], 0, 2, UIntPtr.Zero);
        }
    }
}