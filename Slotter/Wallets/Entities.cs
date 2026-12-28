namespace Slotter.Wallets;

public enum WalletTransactionKind
{
    /// <summary>Added by staff, e.g. a top-up paid at the desk.</summary>
    Credit,

    /// <summary>Taken by staff, e.g. a payout.</summary>
    Debit,

    /// <summary>Pays a booking or registration.</summary>
    Payment,

    /// <summary>Gives back a payment from the wallet or a manual payment of a booking or registration.</summary>
    Refund,
}

/// <summary>
/// One change of a user's wallet. The balance is the sum of the signed amounts (<see cref="WalletRules.Signed"/>). Transactions are never
/// changed; they are deleted with their account.
/// </summary>
public class WalletTransaction
{
    public const int ReasonMaxLength = 200;

    public int Id { get; set; }

    /// <summary>Owner of the wallet.</summary>
    public string UserId { get; set; } = "";

    public WalletTransactionKind Kind { get; set; }

    /// <summary>Above 0; the kind gives the sign.</summary>
    public decimal Amount { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>The acting user; null for automatic refunds or after that account was deleted.</summary>
    public string? ById { get; set; }

    /// <summary>Reason entered by staff; null for payments and refunds.</summary>
    public string? Reason { get; set; }

    public int? BookingId { get; set; }

    public int? EventRegistrationId { get; set; }

    /// <summary>A <see cref="WalletTransactionKind.Refund"/> of manual payments (not of payments from the wallet).</summary>
    public bool OfManualPayment { get; set; }
}
