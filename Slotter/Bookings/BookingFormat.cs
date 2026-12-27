using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;

namespace Slotter.Bookings;

/// <summary>Display of booking data in the current culture.</summary>
public static class BookingFormat
{
    /// <summary>"Monday, 4 January 2027, 13:00–14:00", or both full dates when the booking spans days.</summary>
    public static string Interval(DateTime start, DateTime end)
    {
        var culture = CultureInfo.CurrentCulture;
        return EndsSameDay(start, end)
            ? $"{start.ToString("D", culture)}, {start.ToString("t", culture)}–{end.ToString("t", culture)}"
            : $"{start.ToString("g", culture)} – {end.ToString("g", culture)}";
    }

    /// <summary>
    /// Interval for lists: "14.01.2030 09:00–11:00" (de), or "14.01.2030 09:00 – 15.01.2030 11:00" when the booking ends on a later
    /// day. An end at midnight of the next day counts as the same day, as in <see cref="Interval"/>.
    /// </summary>
    public static string ShortInterval(DateTime start, DateTime end)
    {
        var culture = CultureInfo.CurrentCulture;
        var from = $"{start.ToString("d", culture)} {start.ToString("t", culture)}";
        return EndsSameDay(start, end)
            ? $"{from}–{end.ToString("t", culture)}"
            : $"{from} – {end.ToString("d", culture)} {end.ToString("t", culture)}";
    }

    /// <summary>
    /// Start time on the booking page: "09:00–11:00", or "09:00 – Mi. 16.01. 09:00" (de) when the end lies on a later day.
    /// An end at midnight of the next day counts as the same day. Weekday and date are joined by <c>Book_EndWeekdayDate</c>: .NET
    /// gives German weekdays without the period ("Mi").
    /// </summary>
    public static string StartTime(DateTime start, DateTime end, IStringLocalizer localizer)
    {
        var culture = CultureInfo.CurrentCulture;
        if (EndsSameDay(start, end))
        {
            return $"{start.ToString("t", culture)}–{end.ToString("t", culture)}";
        }

        var day = localizer["Book_EndWeekdayDate", end.ToString("ddd", culture).TrimEnd('.'), end.ToString(DayMonthPattern(culture), culture)];
        return $"{start.ToString("t", culture)} – {day} {end.ToString("t", culture)}";
    }

    /// <summary>
    /// The short date pattern of <paramref name="culture"/> without the year, e.g. "dd.MM." (de) or "M/d" (en). Removes the year,
    /// quoted literals and the separators left at the start or end; a trailing "." stays, as it belongs to the month ("16.01.").
    /// </summary>
    public static string DayMonthPattern(CultureInfo culture)
    {
        var pattern = Regex.Replace(culture.DateTimeFormat.ShortDatePattern, "y+|'[^']*'", "");
        pattern = pattern.TrimStart(' ', '.', '/', '-', ',').TrimEnd(' ', '/', '-', ',');
        // A single letter would be read as a standard format.
        return pattern.Length == 1 ? "%" + pattern : pattern;
    }

    private static bool EndsSameDay(DateTime start, DateTime end) =>
        start.Date == end.Date || (end.TimeOfDay == TimeSpan.Zero && end.Date == start.Date.AddDays(1));

    /// <summary>"Mon 1/4/2027 8:00 AM": abbreviated weekday and general date and time. ("ddd g" would read "g" as the era.)</summary>
    public static string DayTime(DateTime value)
    {
        var culture = CultureInfo.CurrentCulture;
        return $"{value.ToString("ddd", culture)} {value.ToString("g", culture)}";
    }

    /// <summary>Culture-independent interval for the event log, e.g. "2027-01-04 13:00–14:00".</summary>
    public static string InvariantInterval(DateTime start, DateTime end) =>
        start.Date == end.Date
            ? string.Create(CultureInfo.InvariantCulture, $"{start:yyyy-MM-dd HH:mm}–{end:HH:mm}")
            : string.Create(CultureInfo.InvariantCulture, $"{start:yyyy-MM-dd HH:mm} – {end:yyyy-MM-dd HH:mm}");

    /// <summary>"Prusa MK4 (Material: PLA)" or the resource name alone, in the current UI language.</summary>
    public static string Resource(Booking booking)
    {
        var name = ResourceName(booking);
        if (booking.Values.Count == 0)
        {
            return name;
        }

        var values = booking.Values
            .Select(v => (Option: Localization.Localized.Pick(v.OptionName, v.OptionNameTranslations), Value: Localization.Localized.Pick(v.ValueName, v.ValueNameTranslations)))
            .OrderBy(v => v.Option, StringComparer.CurrentCultureIgnoreCase)
            .Select(v => $"{v.Option}: {v.Value}");
        return $"{name} ({string.Join(", ", values)})";
    }

    /// <summary>The resource name stored with the booking, in the current UI language.</summary>
    public static string ResourceName(Booking booking) => Localization.Localized.Pick(booking.ResourceName, booking.ResourceNameTranslations);

    /// <summary>Display value of a stored attribute: Yes/No for checkboxes, the choice label for selects.</summary>
    public static string Attribute(BookingAttributeValue value, IStringLocalizer localizer) => value.Type switch
    {
        BookingAttributeType.Checkbox => localizer[value.Value == BookingAttributeRules.True ? "Booking_Value_Yes" : "Booking_Value_No"],
        BookingAttributeType.Select => value.ValueLabel ?? value.Value,
        _ => value.Value,
    };
}
