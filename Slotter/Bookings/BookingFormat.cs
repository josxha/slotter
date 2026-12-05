using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Slotter.Bookings;

/// <summary>Display of booking data in the current culture.</summary>
public static class BookingFormat
{
    /// <summary>"Monday, 4 January 2027, 13:00–14:00", or both full dates when the booking spans days.</summary>
    public static string Interval(DateTime start, DateTime end)
    {
        var culture = CultureInfo.CurrentCulture;
        return start.Date == end.Date || (end.TimeOfDay == TimeSpan.Zero && end.Date == start.Date.AddDays(1))
            ? $"{start.ToString("D", culture)}, {start.ToString("t", culture)}–{(end.TimeOfDay == TimeSpan.Zero ? "24:00" : end.ToString("t", culture))}"
            : $"{start.ToString("g", culture)} – {end.ToString("g", culture)}";
    }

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

    /// <summary>"Prusa MK4 (Material: PLA)" or the resource name alone.</summary>
    public static string Item(BookingItem item) =>
        item.Values.Count == 0
            ? item.ResourceName
            : $"{item.ResourceName} ({string.Join(", ", item.Values.OrderBy(v => v.OptionName, StringComparer.CurrentCultureIgnoreCase).Select(v => $"{v.OptionName}: {v.ValueName}"))})";

    public static string Resources(Booking booking) => string.Join(", ", booking.Items.Select(i => i.ResourceName));

    /// <summary>Display value of a stored attribute: Yes/No for checkboxes, the choice label for selects.</summary>
    public static string Attribute(BookingAttributeValue value, IStringLocalizer localizer) => value.Type switch
    {
        BookingAttributeType.Checkbox => localizer[value.Value == BookingAttributeRules.True ? "Booking_Value_Yes" : "Booking_Value_No"],
        BookingAttributeType.Select => value.ValueLabel ?? value.Value,
        _ => value.Value,
    };
}
