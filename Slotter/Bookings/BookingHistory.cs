using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Slotter.Bookings;

/// <summary>
/// Field values of a booking as lines for the history. Interval: start and end as invariant <c>yyyy-MM-ddTHH:mm</c>;
/// resources: <see cref="BookingFormat.Item"/> per resource; note: one entry per line; attributes: <c>Label: value</c> in the
/// booking culture; reminder: <c>true</c>/<c>false</c>.
/// </summary>
public static class BookingHistory
{
    public const string IntervalFormat = "yyyy-MM-dd'T'HH:mm";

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
                [BookingFields.Interval] =
                [
                    booking.Start.ToString(IntervalFormat, CultureInfo.InvariantCulture),
                    booking.End.ToString(IntervalFormat, CultureInfo.InvariantCulture),
                ],
                [BookingFields.Resources] = booking.Items.OrderBy(i => i.ResourceName, StringComparer.CurrentCultureIgnoreCase)
                    .Select(BookingFormat.Item).ToList(),
                [BookingFields.Note] = string.IsNullOrEmpty(booking.Note) ? [] : booking.Note.ReplaceLineEndings("\n").Split('\n').ToList(),
                [BookingFields.Attributes] = booking.Attributes.OrderBy(a => a.Position)
                    .Select(a => $"{a.Label}: {BookingFormat.Attribute(a, localizer)}").ToList(),
                [BookingFields.Reminder] = [booking.SendReminder ? "true" : "false"],
            };
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    /// <summary>The fields whose lines differ, in <see cref="Fields"/> order.</summary>
    public static List<BookingFieldChange> Compare(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        Fields.Where(f => !before[f].SequenceEqual(after[f]))
            .Select(f => new BookingFieldChange(f, before[f], after[f]))
            .ToList();

    /// <summary>Parses an interval line; null if it is not in <see cref="IntervalFormat"/>.</summary>
    public static DateTime? ParseInterval(string line) =>
        DateTime.TryParseExact(line, IntervalFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;
}
