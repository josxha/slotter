using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.History;

namespace Slotter.Bookings;

/// <summary>
/// Field values of a booking as lines for the history. Interval: start and end as invariant <c>yyyy-MM-ddTHH:mm</c>;
/// resources: <see cref="BookingFormat.Item"/> per resource; note: one entry per line; attributes and booking field values asked when booking:
/// <c>Label: value</c> in the booking culture; reminder: <c>true</c>/<c>false</c>.
/// </summary>
public static class BookingHistory
{
    /// <summary>Fields in display order.</summary>
    public static readonly IReadOnlyList<string> Fields =
        [BookingFields.Interval, BookingFields.Resources, BookingFields.Note, BookingFields.Attributes, BookingFields.Reminder];

    /// <summary>All fields of <paramref name="booking"/> (items and attributes sorted as displayed).</summary>
    public static Dictionary<string, List<string>> Snapshot(Booking booking, IStringLocalizer localizer)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(booking.Culture);
            return new Dictionary<string, List<string>>
            {
                [BookingFields.Interval] = FieldHistory.Interval(booking.Start, booking.End),
                [BookingFields.Resources] = booking.Items.OrderBy(i => i.ResourceName, StringComparer.CurrentCultureIgnoreCase)
                    .Select(BookingFormat.Item).ToList(),
                [BookingFields.Note] = FieldHistory.Lines(booking.Note),
                [BookingFields.Attributes] = booking.Attributes.OrderBy(a => a.Position)
                    .Select(a => $"{a.Label}: {BookingFormat.Attribute(a, localizer)}")
                    .Concat(BookingFieldRules.Lines(booking.FieldValues.Where(v => v.Phase == BookingFieldPhase.Booking), localizer))
                    .ToList(),
                [BookingFields.Reminder] = [booking.SendReminder ? "true" : "false"],
            };
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    /// <summary>Feedback answers as "Label: value" lines in the booking culture.</summary>
    public static List<string> FeedbackLines(Booking booking, IEnumerable<BookingFieldValue> values, IStringLocalizer localizer)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(booking.Culture);
            return BookingFieldRules.Lines(values, localizer);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    /// <summary>The fields whose lines differ, in <see cref="Fields"/> order.</summary>
    public static List<BookingFieldChange> Compare(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        FieldHistory.Compare(Fields, before, after, (f, b, a) => new BookingFieldChange(f, b, a));
}
