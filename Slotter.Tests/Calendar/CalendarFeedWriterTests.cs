using System.Text;
using Slotter.Calendar;
using IcalCalendar = Ical.Net.Calendar;

namespace Slotter.Tests.Calendar;

/// <summary>Checks the writer against RFC 5545 rules and parses its output with Ical.Net as a second implementation.</summary>
public sealed class CalendarFeedWriterTests
{
    private static readonly DateTime Now = new(2030, 1, 14, 8, 0, 0, DateTimeKind.Utc);

    private static CalendarFeedEntry Entry(string uid = "booking-1@slotter.example.org", string summary = "Laser cutter",
        string url = "https://slotter.example.org/bookings/1") =>
        new(uid, summary, new DateTime(2030, 1, 15, 9, 0, 0, DateTimeKind.Utc), new DateTime(2030, 1, 15, 10, 30, 0, DateTimeKind.Utc),
            new DateTime(2030, 1, 10, 7, 5, 9, DateTimeKind.Utc), url);

    private static IcalCalendar Parse(string text) => IcalCalendar.Load(text)!;

    [Fact]
    public void Parsed_feed_has_the_calendar_and_entry_fields()
    {
        var text = CalendarFeedWriter.Write("Slotter – jdoe", [Entry()], Now);

        var calendar = Parse(text);
        var entry = Assert.Single(calendar.Events);
        Assert.Equal("PUBLISH", calendar.Method);
        Assert.Equal(CalendarFeedWriter.ProductId, calendar.ProductId);
        Assert.Equal("2.0", calendar.Version);
        Assert.Equal("Slotter – jdoe", calendar.Properties["X-WR-CALNAME"]!.Value);
        Assert.Equal("booking-1@slotter.example.org", entry.Uid);
        Assert.Equal("Laser cutter", entry.Summary);
        Assert.Equal(new DateTime(2030, 1, 15, 9, 0, 0, DateTimeKind.Utc), entry.DtStart!.AsUtc);
        Assert.Equal(new DateTime(2030, 1, 15, 10, 30, 0, DateTimeKind.Utc), entry.DtEnd!.AsUtc);
        Assert.Equal(new DateTime(2030, 1, 10, 7, 5, 9, DateTimeKind.Utc), entry.LastModified!.AsUtc);
        Assert.Equal(Now, entry.DtStamp!.AsUtc);
        Assert.Equal(new Uri("https://slotter.example.org/bookings/1"), entry.Url);
        Assert.Equal("https://slotter.example.org/bookings/1", entry.Description);
        Assert.Equal("CONFIRMED", entry.Status);
    }

    [Fact]
    public void Times_are_written_in_utc_form()
    {
        var text = CalendarFeedWriter.Write("Slotter", [Entry()], Now);

        Assert.Contains("\r\nDTSTART:20300115T090000Z\r\n", text);
        Assert.Contains("\r\nDTEND:20300115T103000Z\r\n", text);
        Assert.Contains("\r\nDTSTAMP:20300114T080000Z\r\n", text);
    }

    [Theory]
    [InlineData("Laser; large, fast")]
    [InlineData(@"C:\path\to")]
    [InlineData("Line one\nLine two")]
    [InlineData("Werkstatt für Ölfarben 🎨 – Einführung")]
    [InlineData("Tab\there")]
    public void Special_characters_round_trip_unchanged(string name)
    {
        var text = CalendarFeedWriter.Write(name, [Entry(summary: name)], Now);

        var calendar = Parse(text);
        Assert.Equal(name, Assert.Single(calendar.Events).Summary);
        Assert.Equal(name, calendar.Properties["X-WR-CALNAME"]!.Value);
    }

    [Theory]
    [InlineData("a\r\nb", @"a\nb")]
    [InlineData("a\rb", @"a\nb")]
    [InlineData("a\u0001b", "ab")]
    [InlineData(@"\;,", @"\\\;\,")]
    public void Escaping_handles_line_breaks_and_control_characters(string value, string escaped) =>
        Assert.Equal(escaped, CalendarFeedWriter.EscapeText(value));

    [Fact]
    public void Long_values_are_folded_into_lines_of_at_most_75_octets_and_parse_back()
    {
        var summary = string.Concat(Enumerable.Repeat("Ölfarben-Werkstatt 🎨 ", 12));
        var url = "https://slotter.example.org/" + new string('x', 200);

        var text = CalendarFeedWriter.Write("Slotter", [Entry(summary: summary, url: url)], Now);

        var lines = text.Split("\r\n")[..^1];
        Assert.All(lines, l => Assert.InRange(Encoding.UTF8.GetByteCount(l), 1, CalendarFeedWriter.MaxLineOctets));
        Assert.Contains(lines, l => l.StartsWith(' '));
        var entry = Assert.Single(Parse(text).Events);
        Assert.Equal(summary, entry.Summary);
        Assert.Equal(new Uri(url), entry.Url);
    }

    [Fact]
    public void Folding_never_splits_a_multi_byte_character()
    {
        var line = "SUMMARY:" + new string('ä', 100) + "🎨🎨🎨";

        var parts = CalendarFeedWriter.Fold(line).ToList();

        Assert.True(parts.Count > 1);
        Assert.All(parts, p => Assert.InRange(Encoding.UTF8.GetByteCount(p), 1, CalendarFeedWriter.MaxLineOctets));
        Assert.Equal(line, parts[0] + string.Concat(parts.Skip(1).Select(p => p[1..])));
        Assert.All(parts, p => Assert.DoesNotContain('\uFFFD', Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(p))));
    }

    [Theory]
    [InlineData(75, 1)]
    [InlineData(76, 2)]
    public void Lines_up_to_75_octets_stay_whole(int octets, int lines)
    {
        var line = "SUMMARY:" + new string('x', octets - 8);

        var parts = CalendarFeedWriter.Fold(line).ToList();

        Assert.Equal(lines, parts.Count);
        Assert.Equal(line, parts[0] + string.Concat(parts.Skip(1).Select(p => p[1..])));
    }

    [Fact]
    public void Text_element_longer_than_a_line_is_split_between_code_points()
    {
        // One grapheme: a letter with 40 combining marks (82 octets).
        var line = "SUMMARY:a" + string.Concat(Enumerable.Repeat("́", 40));

        var parts = CalendarFeedWriter.Fold(line).ToList();

        Assert.True(parts.Count > 1);
        Assert.All(parts, p => Assert.InRange(Encoding.UTF8.GetByteCount(p), 1, CalendarFeedWriter.MaxLineOctets));
        Assert.Equal(line, parts[0] + string.Concat(parts.Skip(1).Select(p => p[1..])));
    }

    [Fact]
    public void Folding_inside_an_escape_sequence_parses_back()
    {
        // "SUMMARY:" is 8 octets, so the backslash of "\," is octet 75 and the comma starts the next line.
        var summary = new string('x', 66) + ",end; a\\b";

        var text = CalendarFeedWriter.Write("Slotter", [Entry(summary: summary)], Now);

        Assert.Contains("SUMMARY:" + new string('x', 66) + "\\\r\n ,end", text);
        Assert.Equal(summary, Assert.Single(Parse(text).Events).Summary);
    }

    [Fact]
    public void Times_that_are_not_utc_are_rejected()
    {
        var local = Entry() with { StartUtc = new DateTime(2030, 1, 15, 9, 0, 0, DateTimeKind.Local) };

        Assert.Throws<ArgumentException>(() => CalendarFeedWriter.Write("Slotter", [local], Now));
        Assert.Throws<ArgumentException>(() => CalendarFeedWriter.Write("Slotter", [Entry()], DateTime.SpecifyKind(Now, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void Short_lines_are_not_folded() =>
        Assert.Equal(["VERSION:2.0"], CalendarFeedWriter.Fold("VERSION:2.0"));

    [Fact]
    public void Lines_end_with_crlf_only()
    {
        var text = CalendarFeedWriter.Write("Slotter", [Entry(summary: "a\nb")], Now);

        Assert.EndsWith("END:VCALENDAR\r\n", text);
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", text);
        Assert.Equal(text.Count(c => c == '\n'), text.Split("\r\n").Length - 1);
        Assert.DoesNotContain("\r\r", text);
    }

    [Fact]
    public void Every_entry_is_written_with_its_own_uid()
    {
        var text = CalendarFeedWriter.Write("Slotter",
            [Entry(), Entry(uid: "event-1@slotter.example.org", summary: "Laser introduction"), Entry(uid: "booking-2@slotter.example.org")], Now);

        var uids = Parse(text).Events.Select(e => e.Uid).ToList();
        Assert.Equal(["booking-1@slotter.example.org", "event-1@slotter.example.org", "booking-2@slotter.example.org"], uids);
    }

    [Fact]
    public void Empty_feed_is_a_valid_calendar()
    {
        var calendar = Parse(CalendarFeedWriter.Write("Slotter", [], Now));

        Assert.Empty(calendar.Events);
        Assert.Equal("PUBLISH", calendar.Method);
    }
}
