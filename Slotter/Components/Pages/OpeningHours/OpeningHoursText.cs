using Slotter.Common;
using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.OpeningHours;
using Slotter.Resources;

namespace Slotter.Components.Pages.OpeningHours;

/// <summary>Formats opening hours values and messages in the current UI culture.</summary>
public static class OpeningHoursText
{
    public static string DayName(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(day);

    public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

    public static string Span(DateSpan span) =>
        span.Start == span.End ? Date(span.Start) : $"{Date(span.Start)}–{Date(span.End)}";

    public static string Windows(IEnumerable<TimeRange> windows) => string.Join(", ", windows);

    public static string Message(IStringLocalizer<AppStrings> l, Message message) =>
        l[message.Key, message.Args.Select(a => Arg(l, a)).ToArray()];

    private static object Arg(IStringLocalizer<AppStrings> l, object arg) => arg switch
    {
        DateOnly d => Date(d),
        DateSpan s => Span(s),
        IEnumerable<TimeRange> r => Windows(r),
        Where { Override: { } o } => l["OpeningHours_Where_Override", Span(o)].Value,
        Where { Period: { } p, Day: { } d } => $"{p}, {DayName(d)}",
        Where { Day: { } d } => DayName(d),
        _ => arg
    };
}
