using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Localization;

namespace Slotter.Wallets;

/// <summary>Reason a wallet change is rejected. UI text from resx <c>Wallet_Problem_{name}</c>.</summary>
public enum WalletProblemCode
{
    NotFound,
    NotAllowed,

    /// <summary>Not above 0 or more than 2 decimals.</summary>
    AmountInvalid,
    ReasonRequired,
    ReasonTooLong,

    /// <summary>The debit exceeds the balance; <see cref="WalletResult.Balance"/> is the balance.</summary>
    BalanceTooLow,
}

public sealed record WalletResult(WalletProblemCode? Problem, decimal Balance = 0m)
{
    public bool Succeeded => Problem is null;
}

/// <summary>A transaction as shown; <see cref="By"/> is null for automatic refunds and deleted accounts.</summary>
/// <param name="Signed">Amount with sign: credits and refunds positive.</param>
/// <param name="Event">The event of a registration's transaction.</param>
public sealed record WalletEntry(int Id, DateTime At, WalletTransactionKind Kind, decimal Amount, decimal Signed, BookingPerson? By, string? Reason,
    int? BookingId, EventLink? Event);

public sealed record WalletView(BookingPerson User, decimal Balance, IReadOnlyList<WalletEntry> Transactions);

public sealed record WalletListItem(BookingPerson User, string? Email, decimal Balance);

/// <summary>
/// Wallets of users (spec wallets): viewing, the staff list, credit and debit. Paying and refunds happen in the booking and registration
/// services and in <see cref="WalletRefundInterceptor"/>.
/// </summary>
public sealed class WalletService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events)
{
    public async Task<bool> CanManageAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        UserIdOf(actor) is { } id && await permissions.HasPermissionAsync(id, Permissions.ManageWallets, ct);

    /// <summary>Balance of <paramref name="userId"/> for pages that already checked access, e.g. the delete dialog of the user page.</summary>
    public async Task<decimal> BalanceAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await WalletLedger.BalanceAsync(db, userId, ct);
    }

    /// <summary>Whether the wallet of <paramref name="userId"/> has a transaction (navigation entry "Wallet").</summary>
    public async Task<bool> HasTransactionsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.WalletTransactions.AnyAsync(t => t.UserId == userId, ct);
    }

    /// <summary>
    /// The wallet of <paramref name="userId"/> (default: the actor's own). Other wallets need "Manage wallets"; null = not found.
    /// </summary>
    public async Task<WalletView?> GetAsync(ClaimsPrincipal actor, string? userId = null, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } actorId)
        {
            return null;
        }

        userId ??= actorId;
        if (userId != actorId && !await permissions.HasPermissionAsync(actorId, Permissions.ManageWallets, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await UserSearch.PersonAsync(db, userId, ct) is not { } user)
        {
            return null;
        }

        var transactions = await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == userId)
            .OrderByDescending(t => t.At).ThenByDescending(t => t.Id).ToListAsync(ct);
        var actorIds = transactions.Select(t => t.ById).OfType<string>().Distinct().ToList();
        var people = new Dictionary<string, BookingPerson>();
        foreach (var id in actorIds)
        {
            if (await UserSearch.PersonAsync(db, id, ct) is { } person)
            {
                people[id] = person;
            }
        }

        var registrationIds = transactions.Select(t => t.EventRegistrationId).OfType<int>().Distinct().ToList();
        var events = (await db.EventRegistrations.AsNoTracking().Where(r => registrationIds.Contains(r.Id)).Include(r => r.Event).ToListAsync(ct))
            .ToDictionary(r => r.Id, r => new EventLink(r.EventId, r.Event!.LocalName()));
        return new WalletView(user, transactions.Sum(t => WalletRules.Signed(t.Kind, t.Amount)),
            transactions.Select(t => new WalletEntry(t.Id, t.At, t.Kind, t.Amount, WalletRules.Signed(t.Kind, t.Amount),
                t.ById is { } by ? people.GetValueOrDefault(by) : null, t.Reason, t.BookingId,
                t.EventRegistrationId is { } r ? events.GetValueOrDefault(r) : null)).ToList());
    }

    /// <summary>
    /// Staff list ("Manage wallets"): users with a balance other than 0, or with a <paramref name="search"/> term all active users that match
    /// it; sorted by user name.
    /// </summary>
    public async Task<List<WalletListItem>> ListAsync(ClaimsPrincipal actor, string? search, CancellationToken ct = default)
    {
        if (!await CanManageAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var balances = await db.WalletTransactions.GroupBy(t => t.UserId)
            .Select(g => new
            {
                g.Key,
                Balance = g.Sum(t => t.Kind == WalletTransactionKind.Credit || t.Kind == WalletTransactionKind.Refund ? t.Amount : -t.Amount),
            })
            .ToDictionaryAsync(x => x.Key, x => x.Balance, ct);
        var users = db.Users.AsNoTracking();
        if (UserSearch.NormalizeTerm(search) is { } term)
        {
            users = users.Where(u => !u.IsDeactivated).Matching(term);
        }
        else
        {
            var ids = balances.Where(b => b.Value != 0).Select(b => b.Key).ToList();
            users = users.Where(u => ids.Contains(u.Id));
        }

        var list = await users.OrderBy(u => u.UserName).Take(200)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName, u.Email }).ToListAsync(ct);
        return list.Select(u => new WalletListItem(new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), u.Email,
            balances.GetValueOrDefault(u.Id))).ToList();
    }

    /// <summary>Credits <paramref name="amount"/> to the wallet of <paramref name="userId"/> ("Manage wallets", reason required).</summary>
    public Task<WalletResult> CreditAsync(ClaimsPrincipal actor, string userId, decimal amount, string? reason, CancellationToken ct = default) =>
        ChangeAsync(actor, userId, WalletTransactionKind.Credit, amount, reason, ct);

    /// <summary>Debits <paramref name="amount"/> from the wallet of <paramref name="userId"/>; not below 0.</summary>
    public Task<WalletResult> DebitAsync(ClaimsPrincipal actor, string userId, decimal amount, string? reason, CancellationToken ct = default) =>
        ChangeAsync(actor, userId, WalletTransactionKind.Debit, amount, reason, ct);

    private async Task<WalletResult> ChangeAsync(ClaimsPrincipal actor, string userId, WalletTransactionKind kind, decimal amount, string? reason,
        CancellationToken ct)
    {
        if (!await CanManageAsync(actor, ct))
        {
            return new WalletResult(WalletProblemCode.NotAllowed);
        }

        if (!WalletRules.IsValidAmount(amount))
        {
            return new WalletResult(WalletProblemCode.AmountInvalid);
        }

        var text = WalletRules.CleanReason(reason);
        if (text is null)
        {
            return new WalletResult(WalletProblemCode.ReasonRequired);
        }

        if (text.Length > WalletTransaction.ReasonMaxLength)
        {
            return new WalletResult(WalletProblemCode.ReasonTooLong);
        }

        decimal balance;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            // The transaction takes the write lock before the balance is read, so concurrent debits cannot overdraw the wallet.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (!await db.Users.AnyAsync(u => u.Id == userId, ct))
            {
                return new WalletResult(WalletProblemCode.NotFound);
            }

            balance = await WalletLedger.BalanceAsync(db, userId, ct);
            if (balance + WalletRules.Signed(kind, amount) < 0)
            {
                return new WalletResult(WalletProblemCode.BalanceTooLow, balance);
            }

            WalletLedger.Add(db, userId, kind, amount, default, UserIdOf(actor), clock.UtcNow, reason: text);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), [new WalletMove(userId, kind, amount)], ct);
        return new WalletResult(null, balance + WalletRules.Signed(kind, amount));
    }

    private static string? UserIdOf(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier);
}
