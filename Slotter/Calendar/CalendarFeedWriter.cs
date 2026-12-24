using System.Globalization;
using System.Text;

namespace Slotter.Calendar;

/// <summary>One entry of a calendar feed; all times in UTC.</summary>
public sealed record CalendarFeedEntry(string Uid, string Summary, DateTime StartUtc, DateTime EndUtc, DateTime LastModifiedUtc, string Url);

/// <summary>
/// Writes the subset of iCalendar (RFC 5545) a subscription feed needs: one published calendar of timed events in UTC.
/// Text values are escaped, lines are folded at 75 octets without splitting UTF-8 sequences, and lines end with CRLF.
/// </summary>
public static class CalendarFeedWriter
{
    public const string ProductId = "-//Slotter//Calendar feed//EN";

    /// <summary>Longest content line in octets, without the line break (RFC 5545, 3.1).</summary>
    public const int MaxLineOctets = 75;

    public static string Write(string calendarName, IEnumerable<CalendarFeedEntry> entries, DateTime nowUtc)
    {
        var output = new StringBuilder();
        Line(output, "BEGIN:VCALENDAR");
        Line(output, "VERSION:2.0");
        Line(output, $"PRODID:{ProductId}");
        Line(output, "CALSCALE:GREGORIAN");
        Line(output, "METHOD:PUBLISH");
        Line(output, $"X-WR-CALNAME:{EscapeText(calendarName)}");
        Line(output, "REFRESH-INTERVAL;VALUE=DURATION:PT1H");
        Line(output, "X-PUBLISHED-TTL:PT1H");
        foreach (var entry in entries)
        {
            Line(output, "BEGIN:VEVENT");
            Line(output, $"UID:{EscapeText(entry.Uid)}");
            Line(output, $"DTSTAMP:{Time(nowUtc)}");
            Line(output, $"DTSTART:{Time(entry.StartUtc)}");
            Line(output, $"DTEND:{Time(entry.EndUtc)}");
            Line(output, $"LAST-MODIFIED:{Time(entry.LastModifiedUtc)}");
            Line(output, $"SUMMARY:{EscapeText(entry.Summary)}");
            Line(output, $"URL:{entry.Url}");
            Line(output, $"DESCRIPTION:{EscapeText(entry.Url)}");
            Line(output, "STATUS:CONFIRMED");
            Line(output, "END:VEVENT");
        }

        Line(output, "END:VCALENDAR");
        return output.ToString();
    }

    /// <summary>Escapes a TEXT value: backslash, semicolon, comma and line breaks (RFC 5545, 3.3.11).</summary>
    public static string EscapeText(string value)
    {
        var escaped = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            switch (value[i])
            {
                case '\\': escaped.Append(@"\\"); break;
                case ';': escaped.Append(@"\;"); break;
                case ',': escaped.Append(@"\,"); break;
                case '\r' when i + 1 < value.Length && value[i + 1] == '\n': break; // CRLF counts as one line break
                case '\r' or '\n': escaped.Append(@"\n"); break;
                default:
                    // Other control characters are not allowed in TEXT values.
                    if (!char.IsControl(value[i]) || value[i] == '\t')
                    {
                        escaped.Append(value[i]);
                    }

                    break;
            }
        }

        return escaped.ToString();
    }

    /// <summary>Folds a content line into lines of at most <see cref="MaxLineOctets"/> octets; continuation lines start with a space.</summary>
    public static IEnumerable<string> Fold(string line)
    {
        var current = new StringBuilder();
        var octets = 0;
        var enumerator = StringInfo.GetTextElementEnumerator(line);
        while (enumerator.MoveNext())
        {
            // Whole text elements keep surrogate pairs and combining sequences together.
            var element = enumerator.GetTextElement();
            var size = Encoding.UTF8.GetByteCount(element);
            if (octets + size > MaxLineOctets && current.Length > 0)
            {
                yield return current.ToString();
                current.Clear().Append(' ');
                octets = 1;
            }

            current.Append(element);
            octets += size;
        }

        yield return current.ToString();
    }

    private static void Line(StringBuilder output, string line)
    {
        foreach (var part in Fold(line))
        {
            output.Append(part).Append("\r\n");
        }
    }

    private static string Time(DateTime utc) => utc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
}
