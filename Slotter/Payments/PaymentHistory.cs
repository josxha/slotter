using System.Globalization;
using Slotter.Bookings;

namespace Slotter.Payments;

/// <summary>History lines of a payment change: status, amount from the wallet, manual amount and payment details.</summary>
public static class PaymentHistory
{
    public static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    public static List<BookingFieldChange> Changes(PaymentState before, PaymentState after, string? detailsBefore, string? detailsAfter)
    {
        var changes = new List<BookingFieldChange>();
        if (before.Status != after.Status)
        {
            changes.Add(new BookingFieldChange(BookingFields.Payment, [before.Status.ToString()], [after.Status.ToString()]));
        }

        if (before.Wallet != after.Wallet)
        {
            changes.Add(new BookingFieldChange(BookingFields.PaymentWallet, Lines(before.Wallet), Lines(after.Wallet)));
        }

        if (before.Manual != after.Manual)
        {
            changes.Add(new BookingFieldChange(BookingFields.PaymentManual, Lines(before.Manual), Lines(after.Manual)));
        }

        if (detailsBefore != detailsAfter)
        {
            changes.Add(new BookingFieldChange(BookingFields.PaymentDetails, detailsBefore is null ? [] : [detailsBefore],
                detailsAfter is null ? [] : [detailsAfter]));
        }

        return changes;
    }

    private static List<string> Lines(decimal amount) => amount == 0 ? [] : [Amount(amount)];
}
