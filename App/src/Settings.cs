/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    static class Settings
    {
        public const string Key = @"Software\Group DH\DHIcarus";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "DHIcarus";

        public static int Size = 1;
        public static bool Talk = true;
        public static bool Roam = true;
        public static string Name = "";
        public static string Theme = "light";
        public static string Language = "en";

        public static readonly string SharedFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Group DH");
        public const string SharedThemeFile = "theme.json";

        public static bool Dutch { get { return Language == "nl"; } }

        public static string T(string english, string dutch)
        {
            return Dutch ? dutch : english;
        }

        public static void Load()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (key != null) LoadFrom(key);
            }
            string shared = ReadSharedTheme();
            if (shared != null) Theme = shared;
        }

        static void LoadFrom(RegistryKey key)
        {
            Size = Math.Max(0, Math.Min(2, ReadInt(key, "Size", 1)));
            Talk = ReadInt(key, "Talk", 1) != 0;
            Roam = ReadInt(key, "Roam", 1) != 0;
            Name = (key.GetValue("Name") as string ?? "").Trim();
            string theme = key.GetValue("Theme") as string;
            Theme = theme == "dark" || theme == "system" ? theme : "light";
            Language = key.GetValue("Language") as string == "nl" ? "nl" : "en";
        }

        public static string ReadSharedTheme()
        {
            try
            {
                var match = Regex.Match(File.ReadAllText(Path.Combine(SharedFolder, SharedThemeFile)), "\"theme\"\\s*:\\s*\"(light|dark|system)\"");
                return match.Success ? match.Groups[1].Value : null;
            }
            catch
            {
                return null;
            }
        }

        public static void WriteSharedTheme()
        {
            try
            {
                if (ReadSharedTheme() == Theme) return;
                Directory.CreateDirectory(SharedFolder);
                string file = Path.Combine(SharedFolder, SharedThemeFile), temp = file + ".tmp";
                File.WriteAllText(temp, "{\"theme\":\"" + Theme + "\"}");
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            catch { }
        }

        static int ReadInt(RegistryKey key, string name, int fallback)
        {
            object value = key.GetValue(name);
            return value is int ? (int)value : fallback;
        }

        public static void Save()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(Key))
            {
                key.SetValue("Size", Size, RegistryValueKind.DWord);
                key.SetValue("Talk", Talk ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("Roam", Roam ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("Name", Name ?? "", RegistryValueKind.String);
                key.SetValue("Theme", Theme, RegistryValueKind.String);
                key.SetValue("Language", Language, RegistryValueKind.String);
            }
        }

        public static bool Autostart
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && key.GetValue(RunName) != null;
            }
        }

        public static void SetAutostart(bool on, string exe = null)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, "\"" + (exe ?? Application.ExecutablePath) + "\"");
                else key.DeleteValue(RunName, false);
            }
        }
    }
}