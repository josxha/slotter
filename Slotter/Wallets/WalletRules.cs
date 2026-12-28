namespace Slotter.Wallets;

/// <summary>Rules of wallet amounts, free of storage.</summary>
public static class WalletRules
{
    /// <summary>Credits and refunds add to the balance, debits and payments subtract.</summary>
    public static decimal Signed(WalletTransactionKind kind, decimal amount) =>
        kind is WalletTransactionKind.Credit or WalletTransactionKind.Refund ? amount : -amount;

    /// <summary>Amount the wallet pays of <paramref name="open"/>: all of it, or the whole balance if that is lower.</summary>
    public static decimal PayAmount(decimal balance, decimal open) => Math.Max(0m, Math.Min(balance, open));

    /// <summary>An amount entered by staff: above 0 with at most 2 decimals.</summary>
    public static bool IsValidAmount(decimal amount) => amount > 0 && decimal.Round(amount, 2) == amount;

    /// <summary>Trimmed reason; null if empty.</summary>
    public static string? CleanReason(string? reason) => string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
}
