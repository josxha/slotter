using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Wallets;

/// <summary>A wallet transaction written by an operation, recorded after it committed.</summary>
public sealed record WalletMove(string UserId, WalletTransactionKind Kind, decimal Amount);

/// <summary>Records wallet transactions as "wallet credited/debited/payment/refund" (spec wallets, "Wallet events").</summary>
public static class WalletEvents
{
    public static string Type(WalletTransactionKind kind) => kind switch
    {
        WalletTransactionKind.Credit => EventTypes.Wallets.Credited,
        WalletTransactionKind.Debit => EventTypes.Wallets.Debited,
        WalletTransactionKind.Payment => EventTypes.Wallets.Payment,
        _ => EventTypes.Wallets.Refund,
    };

    public static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Records <paramref name="moves"/>; names the wallet's users as they are now.</summary>
    public static async Task RecordAsync(IEventRecorder events, IDbContextFactory<ApplicationDbContext> dbFactory, EventActor? actor,
        IReadOnlyCollection<WalletMove> moves, CancellationToken ct)
    {
        if (moves.Count == 0)
        {
            return;
        }

        var ids = moves.Select(m => m.UserId).Distinct().ToList();
        Dictionary<string, string?> names;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            names = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName, ct);
        }

        foreach (var move in moves)
        {
            await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Wallets, Type(move.Kind), actor,
                new EventSubject(SubjectTypes.User, move.UserId, names.GetValueOrDefault(move.UserId)),
                new Dictionary<string, string> { [EventDetailKeys.Amount] = Amount(move.Amount) }), ct);
        }
    }
}
