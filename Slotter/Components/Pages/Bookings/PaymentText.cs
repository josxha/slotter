using Microsoft.Extensions.Localization;
using Slotter.Bookings;

namespace Slotter.Components.Pages.Bookings;

/// <summary>Texts of the payment choice.</summary>
public static class PaymentText
{
    /// <summary>Problems of <paramref name="field"/> as one text; a missing purpose only after the first save attempt.</summary>
    public static string? FieldError(BookingCheck? check, string field, bool submitted, IStringLocalizer l)
    {
        var problems = (check?.Problems ?? []).Where(p => p.Field == field && (submitted || p.Code != BookingProblemCode.PurposeRequired)).ToList();
        return problems.Count == 0 ? null : string.Join(" ", problems.Select(p => BookingProblemText.Format(l, p)));
    }

    /// <summary>"paid via &lt;project&gt;" or the payment status.</summary>
    public static string Status(Slotter.Payments.PaymentStatus status, string? project, IStringLocalizer l) =>
        project is not null && status == Slotter.Payments.PaymentStatus.Paid ? l["Payment_PaidVia", project] : l[$"Booking_Payment_{status}"];
}
