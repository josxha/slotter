namespace Slotter.Payments;

/// <summary>
/// Payment state of a booking or registration with a total above 0.
/// </summary>
/// <param name="Wallet">Paid from the wallet (payments minus refunds).</param>
/// <param name="Manual">Paid manually, outside Slotter.</param>
/// <param name="Open">Not covered yet; 0 when paid.</param>
/// <param name="BudgetId">Set when charged to a budget; then the budget pays the whole amount.</param>
public sealed record PaymentState(PaymentStatus Status, decimal Wallet, decimal Manual, decimal Open, int? BudgetId = null)
{
    public static readonly PaymentState None = new(PaymentStatus.NotPaid, 0m, 0m, 0m);
}

/// <summary>
/// The status follows the payments: a budget charge, or payments from the wallet plus manual payments. Paid once they cover the total,
/// otherwise not paid with the open amount.
/// </summary>
public static class PaymentRules
{
    /// <summary>
    /// State of an item with <paramref name="total"/>, <paramref name="wallet"/> paid from the wallet and <paramref name="latest"/> as its
    /// newest payment entry.
    /// </summary>
    public static PaymentState State(decimal total, decimal wallet, Payment? latest)
    {
        if (latest is { Status: PaymentStatus.Paid, BudgetId: { } budgetId })
        {
            return new PaymentState(PaymentStatus.Paid, 0m, 0m, 0m, budgetId);
        }

        var manual = Manual(latest, total, wallet);
        var open = Math.Max(0m, total - wallet - manual);
        return new PaymentState(total > 0 && open == 0 ? PaymentStatus.Paid : PaymentStatus.NotPaid, wallet, manual, open);
    }

    /// <summary>State of an item with <paramref name="total"/> by its newest payment entry <paramref name="latest"/>.</summary>
    public static PaymentState State(decimal total, Payment? latest) => State(total, Wallet(latest), latest);

    /// <summary>Wallet sum of <paramref name="latest"/>; 0 without entry, for a budget charge and for entries from before wallets.</summary>
    public static decimal Wallet(Payment? latest) => latest is null || latest.BudgetId is not null ? 0m : latest.WalletAmount ?? 0m;

    /// <summary>
    /// Manual sum of <paramref name="latest"/>. Entries from before wallets carry no sum: paid then means the whole rest, not paid nothing.
    /// </summary>
    public static decimal Manual(Payment? latest, decimal total, decimal wallet) =>
        latest is null || latest.BudgetId is not null ? 0m
        : latest.ManualAmount ?? (latest.Status == PaymentStatus.Paid ? Math.Max(0m, total - wallet) : 0m);

    /// <summary>
    /// How an excess of payments over a lowered total is refunded: from the wallet part first, then from the manual part. Both parts go
    /// back to the wallet.
    /// </summary>
    public static (decimal FromWallet, decimal FromManual) Excess(decimal total, decimal wallet, decimal manual)
    {
        var excess = Math.Max(0m, wallet + manual - total);
        var fromWallet = Math.Min(excess, wallet);
        return (fromWallet, excess - fromWallet);
    }
}
