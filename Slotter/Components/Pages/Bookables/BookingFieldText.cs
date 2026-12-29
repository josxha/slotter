using Microsoft.Extensions.Localization;
using Slotter.Bookings;

namespace Slotter.Components.Pages.Bookables;

/// <summary>Texts of booking fields on the field pages.</summary>
public static class BookingFieldText
{
    /// <summary>"When booking", "Hand-over" or "As feedback (Staff)".</summary>
    public static string Phase(BookingFieldPhase phase, BookingFieldFilledBy filledBy, IStringLocalizer l) => phase switch
    {
        BookingFieldPhase.Feedback => $"{l["Field_Phase_Feedback"]} ({l[$"Field_FilledBy_{filledBy}"]})",
        BookingFieldPhase.HandOver => l["Field_Phase_HandOver"],
        _ => l["Field_Phase_Booking"],
    };

    /// <summary>Groups, then resources, comma-separated; "—" when unused.</summary>
    public static string UsedBy(BookingFieldSummary field, IStringLocalizer l) =>
        field.Groups.Count + field.Resources.Count == 0 ? l["Field_UsedBy_None"] : string.Join(", ", field.Groups.Concat(field.Resources));
}
