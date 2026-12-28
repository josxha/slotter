namespace Slotter.Payments;

/// <summary>Payment settings, bound from the "Payments" configuration section.</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>
    /// Time to pay a booking or registration saved with an open amount, counted from saving; the deadline is never later than the start
    /// (see <see cref="PaymentConfirmation.Deadline"/>).
    /// </summary>
    public TimeSpan Deadline { get; set; } = TimeSpan.FromHours(24);
}
