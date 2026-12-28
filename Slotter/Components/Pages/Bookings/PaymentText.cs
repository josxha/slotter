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

    /// <summary>"paid via &lt;budget&gt;" or the payment status.</summary>
    public static string Status(Slotter.Payments.PaymentStatus status, string? budget, IStringLocalizer l) =>
        budget is not null && status == Slotter.Payments.PaymentStatus.Paid ? l["Payment_PaidVia", budget] : l[$"Booking_Payment_{status}"];

    /// <summary>
    /// Status in lists: "awaiting payment until …" with the open amount, "not paid in time", "paid via &lt;budget&gt;", "paid" or "not paid",
    /// with the open amount when part is paid.
    /// </summary>
    public static string Summary(BookingSummary booking, string currency, IStringLocalizer l, LocalClock clock) =>
        booking.Payment is not { } status ? ""
        : booking.AwaitingUntil is { } due
            ? l["Payment_AwaitingUntil", BookingFormat.DayTime(clock.ToLocal(due)), Slotter.Configuration.CurrencyFormat.Format(booking.Open, currency)]
        : booking.ExpiredUnpaid ? l["Payment_ExpiredUnpaid"]
        : status == Slotter.Payments.PaymentStatus.NotPaid && booking.Open > 0 && booking.Open < booking.Total
            ? l["Payment_NotPaidOpen", Slotter.Configuration.CurrencyFormat.Format(booking.Open, currency)]
            : Status(status, booking.PaidVia, l);
}
