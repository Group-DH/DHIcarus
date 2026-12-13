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
        public static bool Social = true;
        public static string Name = "";
        public static string Theme = "light";
        public static string Language = "en";
        public static string Birthday = "";
        public static int CelebratedYear;
        public static bool Link;
        public static int LinkSide;

        public static readonly string SharedFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Group DH");
        public const string SharedThemeFile = "theme.json";
        public const string SharedLanguageFile = "language.json";

        public static readonly string[] Languages = { "en", "nl", "fr", "de" };

        public static bool Dutch { get { return Language == "nl"; } }

        public static string NormalizeLanguage(string value)
        {
            return Array.IndexOf(Languages, value) >= 0 ? value : "en";
        }

        public static string T(string english, string dutch, string french, string german)
        {
            switch (Language)
            {
                case "nl": return dutch;
                case "fr": return french;
                case "de": return german;
                default: return english;
            }
        }

        public static void Load()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (key != null) LoadFrom(key);
            }
            string shared = ReadSharedTheme();
            if (shared != null) Theme = shared;
            string language = ReadSharedLanguage();
            if (language != null) Language = language;
        }

        static void LoadFrom(RegistryKey key)
        {
            Size = Math.Max(0, Math.Min(2, ReadInt(key, "Size", 1)));
            Talk = ReadInt(key, "Talk", 1) != 0;
            Roam = ReadInt(key, "Roam", 1) != 0;
            Social = ReadInt(key, "Social", 1) != 0;
            Name = (key.GetValue("Name") as string ?? "").Trim();
            string theme = key.GetValue("Theme") as string;
            Theme = theme == "dark" || theme == "system" ? theme : "light";
            Language = NormalizeLanguage(key.GetValue("Language") as string);
            Birthday = ParseBirthday(key.GetValue("Birthday") as string) ?? "";
            CelebratedYear = ReadInt(key, "CelebratedYear", 0);
            Link = ReadInt(key, "Link", 0) != 0;
            LinkSide = Math.Max(0, Math.Min(3, ReadInt(key, "LinkSide", 0)));
        }

        public static string ParseBirthday(string text)
        {
            var match = Regex.Match(text ?? "", @"^\s*(\d{1,2})\s*[-/.\s]\s*(\d{1,2})\s*$");
            if (!match.Success) return null;
            int day = int.Parse(match.Groups[1].Value), month = int.Parse(match.Groups[2].Value);
            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(2024, month)) return null;
            return day.ToString("00") + "-" + month.ToString("00");
        }

        public static DateTime? BirthdayDate
        {
            get
            {
                if (Birthday.Length != 5) return null;
                int day = int.Parse(Birthday.Substring(0, 2)), month = int.Parse(Birthday.Substring(3, 2));
                int year = DateTime.Today.Year;
                if (month == 2 && day == 29 && !DateTime.IsLeapYear(year)) year = 2024;
                return new DateTime(year, month, day);
            }
        }

        public static bool IsBirthday(DateTime day)
        {
            return Birthday.Length == 5 && Birthday == day.ToString("dd-MM");
        }

        public static string ReadSharedTheme()
        {
            return ReadShared(SharedThemeFile, "theme", "light|dark|system");
        }

        public static void WriteSharedTheme()
        {
            if (ReadSharedTheme() != Theme) WriteShared(SharedThemeFile, "theme", Theme);
        }

        public static string ReadSharedLanguage()
        {
            return ReadShared(SharedLanguageFile, "language", "en|nl|fr|de");
        }

        public static void WriteSharedLanguage()
        {
            if (ReadSharedLanguage() != Language) WriteShared(SharedLanguageFile, "language", Language);
        }

        static string ReadShared(string name, string field, string values)
        {
            try
            {
                var match = Regex.Match(File.ReadAllText(Path.Combine(SharedFolder, name)), "\"" + field + "\"\\s*:\\s*\"(" + values + ")\"");
                return match.Success ? match.Groups[1].Value : null;
            }
            catch
            {
                return null;
            }
        }

        static void WriteShared(string name, string field, string value)
        {
            try
            {
                Directory.CreateDirectory(SharedFolder);
                string file = Path.Combine(SharedFolder, name), temp = file + ".tmp";
                File.WriteAllText(temp, "{\"" + field + "\":\"" + value + "\"}");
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
                key.SetValue("Social", Social ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("Name", Name ?? "", RegistryValueKind.String);
                key.SetValue("Theme", Theme, RegistryValueKind.String);
                key.SetValue("Language", Language, RegistryValueKind.String);
                key.SetValue("Birthday", Birthday ?? "", RegistryValueKind.String);
                key.SetValue("CelebratedYear", CelebratedYear, RegistryValueKind.DWord);
                key.SetValue("Link", Link ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("LinkSide", LinkSide, RegistryValueKind.DWord);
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