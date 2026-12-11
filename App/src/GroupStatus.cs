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

    static class GroupStatus
    {
        public const string MailFile = "mail.json", TerminalFile = "terminal.json";

        static Dictionary<string, object> Read(string name)
        {
            try
            {
                string text = File.ReadAllText(Path.Combine(Settings.SharedFolder, name));
                return new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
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