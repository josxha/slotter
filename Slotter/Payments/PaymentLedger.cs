using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Wallets;

namespace Slotter.Payments;

/// <summary>Reads and writes the payment state of one booking or registration inside the caller's transaction.</summary>
public static class PaymentLedger
{
    /// <summary>Newest payment entry of <paramref name="subject"/>; null if it has none.</summary>
    public static Task<Payment?> LatestAsync(ApplicationDbContext db, PaymentSubject subject, CancellationToken ct) =>
        subject.BookingId is { } bookingId
            ? PaymentQueries.LatestOfBookingAsync(db, bookingId, ct)
            : PaymentQueries.LatestOfRegistrationAsync(db, subject.RegistrationId!.Value, ct);

    /// <summary>Current state of <paramref name="subject"/> with <paramref name="total"/>.</summary>
    public static async Task<PaymentState> StateAsync(ApplicationDbContext db, PaymentSubject subject, decimal total, CancellationToken ct) =>
        PaymentRules.State(total, await LatestAsync(db, subject, ct));

    /// <summary>
    /// Adds a payment entry when the status, the wallet sum, the manual sum or the details of <paramref name="subject"/> changed. <paramref name="manual"/>
    /// replaces the manual sum when given, <paramref name="details"/> the details when <paramref name="setDetails"/> is true.
    /// <paramref name="before"/> is the state before wallet transactions the caller already saved. Saves.
    /// </summary>
    public static async Task<PaymentSync> SyncAsync(ApplicationDbContext db, PaymentSubject subject, decimal total, string? actorId, DateTime at,
        CancellationToken ct, decimal? manual = null, string? details = null, bool setDetails = false, PaymentState? before = null)
    {
        var latest = await LatestAsync(db, subject, ct);
        var wallet = await WalletLedger.PaidAsync(db, subject, ct);
        before ??= PaymentRules.State(total, latest);
        if (latest is { Status: PaymentStatus.Paid, BudgetId: not null })
        {
            return new PaymentSync(before, PaymentRules.State(total, latest), latest.Details, latest.Details);
        }

        var entry = new Payment
        {
            BookingId = subject.BookingId, EventRegistrationId = subject.RegistrationId, At = at, ById = actorId,
            ManualAmount = manual ?? PaymentRules.Manual(latest, total, wallet), WalletAmount = wallet, Details = setDetails ? details : latest?.Details,
        };
        var after = PaymentRules.State(total, wallet, entry);
        entry.Status = after.Status;
        var result = new PaymentSync(before, after, latest?.Details, entry.Details);
        var unchanged = latest is null
            ? entry is { Status: PaymentStatus.NotPaid, ManualAmount: 0, WalletAmount: 0, Details: null }
            : latest.Status == entry.Status && PaymentRules.Manual(latest, total, wallet) == entry.ManualAmount
              && PaymentRules.Wallet(latest) == wallet && latest.Details == entry.Details;
        if (!unchanged)
        {
            db.Payments.Add(entry);
            await db.SaveChangesAsync(ct);
        }

        return result;
    }
}

/// <summary>Payment state before and after a change, with the payment details.</summary>
public sealed record PaymentSync(PaymentState Before, PaymentState After, string? DetailsBefore, string? DetailsAfter)
{
    public bool StatusChanged => Before.Status != After.Status;

    public List<Bookings.BookingFieldChange> Changes => PaymentHistory.Changes(Before, After, DetailsBefore, DetailsAfter);
}
