/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace DHIcarus
{
    sealed class Meeting
    {
        public string Id, Title;
        public DateTime Start;
    }

    sealed class MailStatus
    {
        public int Unread;
        public DateTime Updated;
        public readonly List<Meeting> Meetings = new List<Meeting>();
        public bool Fresh { get { return DateTime.UtcNow - Updated < TimeSpan.FromMinutes(5); } }
    }

    sealed class TerminalStatus
    {
        public long Id;
        public DateTime At;
        public double Seconds;
        public bool Ok;
    }

    sealed class FileStatus
    {
        public bool Busy;
        public float Progress;
        public DateTime Updated;
        public int Pid;
    }

    sealed class ComposeStatus
    {
        public bool Composing;
        public int Pid;
    }

    static class GroupStatus
    {
        public const string MailFile = "mail.json", TerminalFile = "terminal.json", FilesFile = "file.json", ComposeFile = "compose.json";

        sealed class Cached
        {
            public DateTime Stamp;
            public long Length;
            public Dictionary<string, object> Data;
        }

        static readonly Dictionary<string, Cached> cache = new Dictionary<string, Cached>();

        static Dictionary<string, object> Read(string name)
        {
            try
            {
                var info = new FileInfo(Path.Combine(Settings.SharedFolder, name));
                if (!info.Exists || info.Length > 64 * 1024) return null;
                Cached hit;
                if (cache.TryGetValue(name, out hit) && hit.Stamp == info.LastWriteTimeUtc && hit.Length == info.Length) return hit.Data;
                string text = File.ReadAllText(info.FullName);
                var data = new JavaScriptSerializer { MaxJsonLength = 64 * 1024, RecursionLimit = 8 }.DeserializeObject(text) as Dictionary<string, object>;
                cache[name] = new Cached { Stamp = info.LastWriteTimeUtc, Length = info.Length, Data = data };
                return data;
            }
            catch
            {
                return null;
            }
        }

        static int Number(Dictionary<string, object> data, string key)
        {
            object value;
            try { return data.TryGetValue(key, out value) && value != null ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : 0; }
            catch { return 0; }
        }

        public static FileStatus Files()
        {
            var data = Read(FilesFile);
            if (data == null) return null;
            object busy, progress, updated;
            data.TryGetValue("busy", out busy);
            data.TryGetValue("progress", out progress);
            data.TryGetValue("updated", out updated);
            float p = -1;
            try { if (progress != null) p = (float)Convert.ToDouble(progress, CultureInfo.InvariantCulture); } catch { }
            return new FileStatus { Busy = busy is bool && (bool)busy, Progress = p >= 0 && p <= 1 ? p : -1, Updated = Time(updated), Pid = Number(data, "pid") };
        }

        public static ComposeStatus Compose()
        {
            var data = Read(ComposeFile);
            if (data == null) return null;
            object composing;
            data.TryGetValue("composing", out composing);
            return new ComposeStatus { Composing = composing is bool && (bool)composing, Pid = Number(data, "pid") };
        }

        static DateTime Time(object value)
        {
            DateTime when;
            return value is string && DateTime.TryParse((string)value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out when) ? when : DateTime.MinValue;
        }

        public static MailStatus Mail()
        {
            var data = Read(MailFile);
            if (data == null) return null;
            var status = new MailStatus();
            object value;
            if (data.TryGetValue("unread", out value)) status.Unread = Math.Max(0, Convert.ToInt32(value));
            if (data.TryGetValue("updated", out value)) status.Updated = Time(value);
            if (data.TryGetValue("events", out value) && value is object[])
                foreach (var item in (object[])value)
                {
                    var e = item as Dictionary<string, object>;
                    if (e == null) continue;
                    object id, title, start;
                    e.TryGetValue("id", out id);
                    e.TryGetValue("title", out title);
                    e.TryGetValue("start", out start);
                    var when = Time(start);
                    if (when == DateTime.MinValue) continue;
                    status.Meetings.Add(new Meeting { Id = Convert.ToString(id, CultureInfo.InvariantCulture) + "@" + when.Ticks, Title = title as string ?? "", Start = when });
                }
            return status;
        }

        public static TerminalStatus Terminal()
        {
            var data = Read(TerminalFile);
            if (data == null) return null;
            object id, at, seconds, ok;
            data.TryGetValue("id", out id);
            data.TryGetValue("at", out at);
            data.TryGetValue("seconds", out seconds);
            data.TryGetValue("ok", out ok);
            try
            {
                return new TerminalStatus { Id = Convert.ToInt64(id), At = Time(at), Seconds = Convert.ToDouble(seconds, CultureInfo.InvariantCulture), Ok = ok is bool && (bool)ok };
            }
            catch
            {
                return null;
            }
        }
    }
}