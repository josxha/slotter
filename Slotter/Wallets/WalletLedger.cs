using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Payments;

namespace Slotter.Wallets;

/// <summary>
/// Wallet reads and writes inside the caller's transaction, so that the balance check and the write see the same data (WriteLock).
/// Writes save at once.
/// </summary>
public static class WalletLedger
{
    /// <summary>Balance of the wallet of <paramref name="userId"/>.</summary>
    public static Task<decimal> BalanceAsync(ApplicationDbContext db, string userId, CancellationToken ct) =>
        db.WalletTransactions.Where(t => t.UserId == userId).SumAsync(t =>
            t.Kind == WalletTransactionKind.Credit || t.Kind == WalletTransactionKind.Refund ? t.Amount : -t.Amount, ct);

    /// <summary>Paid from the wallet for <paramref name="subject"/>: payments minus refunds of payments.</summary>
    public static Task<decimal> PaidAsync(ApplicationDbContext db, PaymentSubject subject, CancellationToken ct) =>
        Of(db, subject).Where(t => !t.OfManualPayment)
            .SumAsync(t => t.Kind == WalletTransactionKind.Payment ? t.Amount : t.Kind == WalletTransactionKind.Refund ? -t.Amount : 0m, ct);

    /// <summary>Sum of manual payments of <paramref name="subject"/> already refunded to the wallet.</summary>
    public static Task<decimal> ManualRefundedAsync(ApplicationDbContext db, PaymentSubject subject, CancellationToken ct) =>
        Of(db, subject).Where(t => t.OfManualPayment).SumAsync(t => t.Amount, ct);

    /// <summary>
    /// Pays up to <paramref name="open"/> of <paramref name="subject"/> from the wallet of <paramref name="userId"/>: all of it, or the whole
    /// balance if that is lower. Returns the amount paid; 0 if the balance is 0 (nothing is written).
    /// </summary>
    public static async Task<decimal> PayAsync(ApplicationDbContext db, string userId, PaymentSubject subject, decimal open, string? actorId,
        DateTime at, CancellationToken ct)
    {
        var amount = WalletRules.PayAmount(await BalanceAsync(db, userId, ct), open);
        if (amount > 0)
        {
            Add(db, userId, WalletTransactionKind.Payment, amount, subject, actorId, at);
            await db.SaveChangesAsync(ct);
        }

        return amount;
    }

    /// <summary>Refunds <paramref name="amount"/> of <paramref name="subject"/> to the wallet of <paramref name="userId"/>.</summary>
    public static async Task RefundAsync(ApplicationDbContext db, string userId, PaymentSubject subject, decimal amount, string? actorId,
        DateTime at, bool ofManualPayment, CancellationToken ct)
    {
        if (amount <= 0)
        {
            return;
        }

        Add(db, userId, WalletTransactionKind.Refund, amount, subject, actorId, at, ofManualPayment);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Adds a transaction to the context without saving.</summary>
    public static WalletTransaction Add(ApplicationDbContext db, string userId, WalletTransactionKind kind, decimal amount, PaymentSubject subject,
        string? actorId, DateTime at, bool ofManualPayment = false, string? reason = null)
    {
        var transaction = new WalletTransaction
        {
            UserId = userId, Kind = kind, Amount = amount, At = at, ById = actorId, Reason = reason,
            BookingId = subject.BookingId, EventRegistrationId = subject.RegistrationId, OfManualPayment = ofManualPayment,
        };
        db.WalletTransactions.Add(transaction);
        return transaction;
    }

    private static IQueryable<WalletTransaction> Of(ApplicationDbContext db, PaymentSubject subject) =>
        subject.BookingId is { } bookingId
            ? db.WalletTransactions.Where(t => t.BookingId == bookingId)
            : db.WalletTransactions.Where(t => t.EventRegistrationId == subject.RegistrationId);
}
