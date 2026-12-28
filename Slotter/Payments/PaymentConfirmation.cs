namespace Slotter.Payments;

/// <summary>
/// When bookings and registrations are valid: with an amount above 0 they await payment after saving until their payments cover the
/// amount, then they are confirmed for good. Awaiting entries hold their instance or place until the deadline; then the minute job cancels
/// them. All times are UTC.
/// </summary>
public static class PaymentConfirmation
{
    /// <summary>Saved with an open amount, not confirmed and not cancelled.</summary>
    public static bool IsAwaiting(DateTime? cancelledAt, DateTime? confirmedAt, DateTime? dueAt) =>
        cancelledAt is null && confirmedAt is null && dueAt is not null;

    /// <summary>Cancelled without acting user at or after the deadline while awaiting payment.</summary>
    public static bool Expired(DateTime? cancelledAt, string? cancelledById, DateTime? confirmedAt, DateTime? dueAt) =>
        cancelledAt is { } at && cancelledById is null && confirmedAt is null && dueAt is { } due && at >= due;

    /// <summary>Whether an entry with <paramref name="amount"/> is confirmed when saved with <paramref name="state"/>.</summary>
    public static bool ConfirmedWhenSaved(decimal amount, PaymentState state) => amount <= 0 || state.Status == PaymentStatus.Paid;

    /// <summary>Saving time plus <paramref name="deadline"/>, but never later than <paramref name="startUtc"/> and never before saving.</summary>
    public static DateTime Deadline(DateTime savedUtc, DateTime startUtc, TimeSpan deadline)
    {
        var due = savedUtc + deadline;
        return due > startUtc ? (startUtc > savedUtc ? startUtc : savedUtc) : due;
    }
}

/// <summary>Deadline (local wall-clock time) and open amount of an item awaiting payment, for emails and pages.</summary>
public sealed record PaymentDue(DateTime Deadline, decimal Open);
