using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskHaven.Agenda;

/// <summary>One concrete appointment, times already converted to the PC's local time.</summary>
public sealed record Appointment(DateTime Start, DateTime End, bool AllDay, string Title, string Location, int Calendar);

/// <summary>Small iCalendar (RFC 5545) reader: events, time zones, repetitions, exceptions.</summary>
public static class Ics
{
    sealed class Raw
    {
        public string Uid = "", Title = "", Location = "", Rule = "";
        public Stamp? Start, End, RecurrenceId;
        public TimeSpan? Duration;
        public List<Stamp> Excluded = new(), Added = new();
        public bool Cancelled;
    }

    /// <summary>Wall clock time plus its zone (null = floating, i.e. local).</summary>
    readonly record struct Stamp(DateTime Wall, TimeZoneInfo? Zone, bool DateOnly)
    {
        public DateTime ToLocal(DateTime wall)
        {
            if (DateOnly || Zone == null) return wall;
            var w = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
            if (Zone.IsInvalidTime(w)) w = w.AddHours(1); // skipped by daylight saving
            return TimeZoneInfo.ConvertTime(w, Zone, TimeZoneInfo.Local);
        }
        public DateTime Local => ToLocal(Wall);
    }

    /// <summary>All appointments that overlap [from, to), sorted by start.</summary>
    public static List<Appointment> Read(string text, DateTime from, DateTime to, int calendar = 0)
    {
        if (!text.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("not an iCalendar file");

        var events = Parse(text);
        // Single occurrences that were moved or deleted replace the generated ones.
        var overridden = events.Where(e => e.RecurrenceId != null)
            .Select(e => (e.Uid, e.RecurrenceId!.Value.Local)).ToHashSet();

        var result = new List<Appointment>();
        foreach (var e in events)
        {
            if (e.Start is not Stamp start) continue;
            var length = e.End is Stamp end ? end.Local - start.Local
                : e.Duration ?? (start.DateOnly ? TimeSpan.FromDays(1) : TimeSpan.Zero);

            IEnumerable<DateTime> starts;
            if (e.RecurrenceId != null || (e.Rule.Length == 0 && e.Added.Count == 0))
                starts = new[] { start.Local };
            else
            {
                var excluded = e.Excluded.Select(x => x.Local).ToHashSet();
                var generated = e.Rule.Length > 0 ? Expand(start, e.Rule, to) : new[] { start.Local };
                starts = generated.Concat(e.Added.Select(a => a.Local)).Distinct()
                    .Where(s => !excluded.Contains(s) && !overridden.Contains((e.Uid, s)));
            }

            if (e.Cancelled) continue;
            foreach (var s in starts)
            {
                var stop = s + length;
                bool visible = s < to && (stop > from || (length == TimeSpan.Zero && s >= from));
                if (visible) result.Add(new Appointment(s, stop, start.DateOnly, e.Title, e.Location, calendar));
            }
        }
        return result.OrderBy(a => a.Start).ThenByDescending(a => a.AllDay).ThenBy(a => a.Title).ToList();
    }

    // ---------------------------------------------------------------- reading

    static List<Raw> Parse(string text)
    {
        var lines = new List<string>();
        using (var reader = new StringReader(text))
            for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
            {
                if (line.Length > 0 && (line[0] == ' ' || line[0] == '\t') && lines.Count > 0) lines[^1] += line[1..]; // folded
                else lines.Add(line);
            }

        var events = new List<Raw>();
        Raw? current = null;
        int nested = 0; // alarms inside an event have their own properties
        foreach (var line in lines)
        {
            if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase)) { current = new Raw(); nested = 0; continue; }
            if (current == null) continue;
            if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase)) { events.Add(current); current = null; continue; }
            if (line.StartsWith("BEGIN:", StringComparison.OrdinalIgnoreCase)) { nested++; continue; }
            if (line.StartsWith("END:", StringComparison.OrdinalIgnoreCase)) { nested--; continue; }
            if (nested > 0) continue;

            // NAME;PARAM=x;PARAM="a:b":VALUE
            int colon = -1;
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') quoted = !quoted;
                else if (line[i] == ':' && !quoted) { colon = i; break; }
            }
            if (colon < 0) continue;
            var head = line[..colon].Split(';');
            var value = line[(colon + 1)..];
            string? zone = head.Skip(1).FirstOrDefault(p => p.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase))?[5..].Trim('"');

            switch (head[0].ToUpperInvariant())
            {
                case "UID": current.Uid = value; break;
                case "SUMMARY": current.Title = Unescape(value); break;
                case "LOCATION": current.Location = Unescape(value); break;
                case "RRULE": current.Rule = value; break;
                case "STATUS": current.Cancelled = value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase); break;
                case "DTSTART": current.Start = ParseStamp(value, zone); break;
                case "DTEND": current.End = ParseStamp(value, zone); break;
                case "RECURRENCE-ID": current.RecurrenceId = ParseStamp(value, zone); break;
                case "DURATION": current.Duration = ParseDuration(value); break;
                case "EXDATE":
                    foreach (var v in value.Split(',')) if (ParseStamp(v, zone) is Stamp x) current.Excluded.Add(x);
                    break;
                case "RDATE":
                    foreach (var v in value.Split(',')) if (ParseStamp(v, zone) is Stamp r) current.Added.Add(r);
                    break;
            }
        }
        return events;
    }

    static string Unescape(string s)
    {
        var b = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                char n = s[++i];
                b.Append(n is 'n' or 'N' ? ' ' : n);
            }
            else b.Append(s[i]);
        }
        return b.ToString().Trim();
    }

    static Stamp? ParseStamp(string value, string? zoneId)
    {
        value = value.Trim();
        var inv = CultureInfo.InvariantCulture;
        if (value.Length == 8 && DateTime.TryParseExact(value, "yyyyMMdd", inv, DateTimeStyles.None, out var day))
            return new Stamp(day, null, true);
        bool utc = value.EndsWith('Z');
        if (!DateTime.TryParseExact(value.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", inv, DateTimeStyles.None, out var t)) return null;
        TimeZoneInfo? zone = null;
        if (utc) zone = TimeZoneInfo.Utc;
        else if (zoneId != null)
        {
            try { zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId); } // Windows and IANA names both work
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { }
        }
        return new Stamp(t, zone, false);
    }

    static TimeSpan? ParseDuration(string v)
    {
        var total = TimeSpan.Zero;
        int number = 0;
        bool negative = v.StartsWith('-');
        foreach (var c in v)
        {
            if (char.IsDigit(c)) { number = number * 10 + (c - '0'); continue; }
            total += c switch
            {
                'W' => TimeSpan.FromDays(7 * number),
                'D' => TimeSpan.FromDays(number),
                'H' => TimeSpan.FromHours(number),
                'M' => TimeSpan.FromMinutes(number),
                'S' => TimeSpan.FromSeconds(number),
                _ => TimeSpan.Zero,
            };
            number = 0;
        }
        return negative ? -total : total;
    }

    // ---------------------------------------------------------------- repetitions

    static readonly string[] DayNames = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };

    /// <summary>Local start times of a repeating event, up to <paramref name="to"/>.</summary>
    static IEnumerable<DateTime> Expand(Stamp start, string rule, DateTime to)
    {
        var parts = rule.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
            .ToDictionary(p => p[0].ToUpperInvariant(), p => p[1].ToUpperInvariant());

        string freq = parts.GetValueOrDefault("FREQ", "");
        int interval = Math.Max(1, Number(parts, "INTERVAL", 1));
        int count = Number(parts, "COUNT", int.MaxValue);
        DateTime? until = null;
        if (parts.TryGetValue("UNTIL", out var u) && ParseStamp(u, null) is Stamp us)
            until = us.DateOnly ? us.Wall.AddDays(1).AddTicks(-1) : us.Local;

        var byDay = new List<(int Nth, DayOfWeek Day)>();
        if (parts.TryGetValue("BYDAY", out var bd))
            foreach (var item in bd.Split(','))
            {
                if (item.Length < 2) continue;
                int d = Array.IndexOf(DayNames, item[^2..]);
                if (d < 0) continue;
                int.TryParse(item[..^2], out int nth);
                byDay.Add((nth, (DayOfWeek)d));
            }
        var byMonthDay = List(parts, "BYMONTHDAY");
        var byMonth = List(parts, "BYMONTH");
        var bySetPos = List(parts, "BYSETPOS");
        int weekStart = Math.Max(0, Array.IndexOf(DayNames, parts.GetValueOrDefault("WKST", "MO")));

        var first = start.Wall.Date;
        var time = start.Wall.TimeOfDay;
        int produced = 0;

        for (int i = 0; i < 40000; i++)
        {
            var days = new List<DateTime>();
            DateTime period;
            switch (freq)
            {
                case "DAILY":
                    period = first.AddDays((double)i * interval);
                    if ((byDay.Count == 0 || byDay.Any(x => x.Day == period.DayOfWeek)) &&
                        (byMonth.Count == 0 || byMonth.Contains(period.Month)) &&
                        (byMonthDay.Count == 0 || byMonthDay.Contains(period.Day))) days.Add(period);
                    break;

                case "WEEKLY":
                    period = first.AddDays(-(((int)first.DayOfWeek - weekStart + 7) % 7)).AddDays(7.0 * i * interval);
                    for (int d = 0; d < 7; d++)
                    {
                        var day = period.AddDays(d);
                        bool match = byDay.Count == 0 ? day.DayOfWeek == first.DayOfWeek : byDay.Any(x => x.Day == day.DayOfWeek);
                        if (match && (byMonth.Count == 0 || byMonth.Contains(day.Month))) days.Add(day);
                    }
                    break;

                case "MONTHLY":
                    period = new DateTime(first.Year, first.Month, 1).AddMonths(i * interval);
                    if (byMonth.Count == 0 || byMonth.Contains(period.Month))
                        days.AddRange(InMonth(period, first.Day, byDay, byMonthDay));
                    break;

                case "YEARLY":
                    period = new DateTime(first.Year, 1, 1).AddYears(i * interval);
                    foreach (var month in byMonth.Count > 0 ? byMonth.OrderBy(m => m).ToList() : new List<int> { first.Month })
                        if (month is >= 1 and <= 12)
                            days.AddRange(InMonth(new DateTime(period.Year, month, 1), first.Day, byDay, byMonthDay));
                    break;

                default:
                    yield return start.Local;
                    yield break;
            }

            if (period > to.AddDays(2)) yield break;

            if (bySetPos.Count > 0)
                days = bySetPos.Select(p => p > 0 ? p - 1 : days.Count + p)
                    .Where(p => p >= 0 && p < days.Count).Select(p => days[p]).OrderBy(d => d).ToList();

            foreach (var day in days)
            {
                if (day < first) continue;
                var local = start.ToLocal(day + time);
                if (until is DateTime end && local > end) yield break;
                if (++produced > count) yield break;
                yield return local;
            }
        }
    }

    static IEnumerable<DateTime> InMonth(DateTime month, int startDay, List<(int Nth, DayOfWeek Day)> byDay, List<int> byMonthDay)
    {
        int length = DateTime.DaysInMonth(month.Year, month.Month);
        var all = Enumerable.Range(1, length).Select(d => new DateTime(month.Year, month.Month, d));

        if (byMonthDay.Count > 0)
            return byMonthDay.Select(d => d > 0 ? d : length + d + 1).Where(d => d >= 1 && d <= length)
                .Distinct().OrderBy(d => d).Select(d => new DateTime(month.Year, month.Month, d))
                .Where(d => byDay.Count == 0 || byDay.Any(x => x.Day == d.DayOfWeek));

        if (byDay.Count == 0)
            return startDay <= length ? new[] { new DateTime(month.Year, month.Month, startDay) } : Array.Empty<DateTime>();

        var picked = new SortedSet<DateTime>();
        foreach (var (nth, weekday) in byDay)
        {
            var matches = all.Where(d => d.DayOfWeek == weekday).ToList();
            if (nth == 0) picked.UnionWith(matches);
            else
            {
                int index = nth > 0 ? nth - 1 : matches.Count + nth;
                if (index >= 0 && index < matches.Count) picked.Add(matches[index]);
            }
        }
        return picked;
    }

    static int Number(Dictionary<string, string> parts, string key, int fallback) =>
        parts.TryGetValue(key, out var v) && int.TryParse(v, out int n) ? n : fallback;

    static List<int> List(Dictionary<string, string> parts, string key) =>
        parts.TryGetValue(key, out var v)
            ? v.Split(',').Select(x => int.TryParse(x, out int n) ? n : 0).Where(n => n != 0).ToList()
            : new List<int>();
}
