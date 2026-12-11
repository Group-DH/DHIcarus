/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Drawing;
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

    sealed class AgendaItem
    {
        public long Id;
        public string Title;
        public DateTime Start, End;
        public bool AllDay;
        public Color Color;
    }

    sealed class RecentMail
    {
        public long Account, Folder, Uid;
        public string From, Subject;
        public DateTime Date;
        public string Key { get { return "mail:" + Account + ":" + Folder + ":" + Uid; } }
    }

    sealed class MailStatus
    {
        public int Unread;
        public DateTime Updated;
        public bool HasCalendar;
        public readonly List<Meeting> Meetings = new List<Meeting>();
        public readonly List<AgendaItem> Agenda = new List<AgendaItem>();
        public readonly List<RecentMail> Recent = new List<RecentMail>();
        public bool Fresh { get { return DateTime.UtcNow - Updated < TimeSpan.FromMinutes(5); } }
    }

    sealed class TerminalStatus
    {
        public long Id;
        public DateTime At;
        public double Seconds;
        public bool Ok;
    }

    static class GroupStatus
    {
        public const string MailFile = "mail.json", TerminalFile = "terminal.json";

        static MailStatus cachedMail;
        static DateTime cachedStamp;

        static Dictionary<string, object> Read(string name)
        {
            try
            {
                string text = File.ReadAllText(Path.Combine(Settings.SharedFolder, name));
                return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text) as Dictionary<string, object>;
            }
            catch
            {
                return null;
            }
        }

        static DateTime Time(object value)
        {
            DateTime when;
            return value is string && DateTime.TryParse((string)value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out when) ? when : DateTime.MinValue;
        }

        static DateTime Day(object value)
        {
            DateTime when;
            return value is string && DateTime.TryParseExact((string)value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out when) ? when : DateTime.MinValue;
        }

        static Color ColorOf(object value)
        {
            var text = value as string;
            if (text == null || text.Length != 7 || text[0] != '#') return Theme.Brand;
            int rgb;
            return int.TryParse(text.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb) ? Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255) : Theme.Brand;
        }

        static long Number(Dictionary<string, object> data, string key)
        {
            object value;
            try { return data.TryGetValue(key, out value) && value != null ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : 0; }
            catch { return 0; }
        }

        static string Text(Dictionary<string, object> data, string key)
        {
            object value;
            return data.TryGetValue(key, out value) ? value as string ?? "" : "";
        }

        public static MailStatus Mail()
        {
            DateTime stamp;
            try { stamp = File.GetLastWriteTimeUtc(Path.Combine(Settings.SharedFolder, MailFile)); }
            catch { return null; }
            if (cachedMail != null && stamp == cachedStamp) return cachedMail;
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
            if (data.TryGetValue("calendar", out value) && value is object[])
            {
                status.HasCalendar = true;
                foreach (var item in (object[])value)
                {
                    var e = item as Dictionary<string, object>;
                    if (e == null) continue;
                    object allDay, start, end, color;
                    e.TryGetValue("allDay", out allDay);
                    e.TryGetValue("start", out start);
                    e.TryGetValue("end", out end);
                    e.TryGetValue("color", out color);
                    bool whole = allDay is bool && (bool)allDay;
                    var from = whole ? Day(start) : Time(start);
                    var to = whole ? Day(end) : Time(end);
                    if (from == DateTime.MinValue) continue;
                    if (!whole) { from = from.ToLocalTime(); to = to == DateTime.MinValue ? from : to.ToLocalTime(); }
                    else if (to <= from) to = from.AddDays(1);
                    status.Agenda.Add(new AgendaItem { Id = Number(e, "id"), Title = Text(e, "title"), Start = from, End = to, AllDay = whole, Color = ColorOf(color) });
                }
            }
            if (data.TryGetValue("recent", out value) && value is object[])
                foreach (var item in (object[])value)
                {
                    var m = item as Dictionary<string, object>;
                    if (m == null) continue;
                    object date;
                    m.TryGetValue("date", out date);
                    var when = Time(date);
                    status.Recent.Add(new RecentMail { Account = Number(m, "account"), Folder = Number(m, "folder"), Uid = Number(m, "uid"), From = Text(m, "from"), Subject = Text(m, "subject"), Date = when == DateTime.MinValue ? DateTime.MinValue : when.ToLocalTime() });
                }
            cachedMail = status;
            cachedStamp = stamp;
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