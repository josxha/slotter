namespace Slotter.Payments;

public enum PaymentStatus
{
    NotPaid,
    Paid,
}

/// <summary>
/// One change of the payment status of a booking or an event registration (exactly one of <see cref="BookingId"/> and
/// <see cref="EventRegistrationId"/> is set). The current status is the newest entry; without entries it is <see cref="PaymentStatus.NotPaid"/>.
/// Payments from the wallet are <see cref="Slotter.Wallets.WalletTransaction"/>s; an entry is added whenever they, the manual payment or the
/// status change, and keeps the wallet sum (see <see cref="PaymentRules"/>).
/// </summary>
public class Payment
{
    public const int ProviderMaxLength = 64;

    public const int DetailsMaxLength = 200;

    public int Id { get; set; }

    public int? BookingId { get; set; }

    public int? EventRegistrationId { get; set; }

    public PaymentStatus Status { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>The acting user. Null after that account was deleted or anonymized.</summary>
    public string? ById { get; set; }

    /// <summary>Null for a status set by hand.</summary>
    public string? Provider { get; set; }

    /// <summary>Set on a <see cref="PaymentStatus.Paid"/> entry written by a charge to this budget ("paid via").</summary>
    public int? BudgetId { get; set; }

    /// <summary>
    /// Sum paid manually (outside Slotter) at this entry. Null on entries written before wallets: a <see cref="PaymentStatus.Paid"/> entry
    /// then covers the whole amount, a <see cref="PaymentStatus.NotPaid"/> entry nothing.
    /// </summary>
    public decimal? ManualAmount { get; set; }

    /// <summary>
    /// Sum paid from the wallet at this entry (payments minus refunds). Kept on the entry so that the status stays when the wallet's
    /// transactions are deleted with the account or not restored. Null on entries written before wallets: nothing from the wallet.
    /// </summary>
    public decimal? WalletAmount { get; set; }

    /// <summary>Payment details entered with the last manual payment, e.g. a transaction ID.</summary>
    public string? Details { get; set; }
}
