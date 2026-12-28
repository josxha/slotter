using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Payments;
using Slotter.Wallets;

namespace Slotter.Bookings;

/// <summary>Payments of bookings from the wallet and manual payments (specs wallets, bookings "Manual payment").</summary>
public sealed partial class BookingService
{
    /// <summary>Wallet balance of <paramref name="userId"/> for "Use wallet balance".</summary>
    public async Task<decimal> GetWalletBalanceAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await WalletLedger.BalanceAsync(db, userId, ct);
    }

    /// <summary>
    /// For the edit form: the amount the wallet of the booking's user can cover for booking <paramref name="id"/> (balance plus what the
    /// booking already paid from it) and whether it paid from it.
    /// </summary>
    public async Task<(decimal Available, bool Used)> GetWalletOfBookingAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var userId = await db.Bookings.Where(b => b.Id == id).Select(b => b.UserId).FirstOrDefaultAsync(ct);
        if (userId is null)
        {
            return (0m, false);
        }

        var paid = await WalletLedger.PaidAsync(db, PaymentSubject.Booking(id), ct);
        return (await WalletLedger.BalanceAsync(db, userId, ct) + paid, paid > 0);
    }

    /// <summary>
    /// Pays the open amount of booking <paramref name="id"/> from the wallet of its user ("Pay from wallet"): by that user or holders of
    /// "Book for others", while it is not cancelled, not charged and not paid.
    /// </summary>
    public async Task<BookingResult> PayFromWalletAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        Booking booking;
        PaymentSync sync;
        decimal paid;
        List<PaymentSubject> confirmed;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded is null || !await MaySeeAsync(db, who, loaded, ct) || loaded.UserId is null)
            {
                return BookingResult.Fail(BookingProblemCode.BookingNotFound);
            }

            if (loaded.UserId != actorId && !who.IsStaff)
            {
                return BookingResult.Fail(BookingProblemCode.NotAllowed);
            }

            if (PaymentProblem(loaded) is { } problem)
            {
                return BookingResult.Fail(problem);
            }

            booking = loaded;
            var subject = PaymentSubject.Booking(id);
            var before = await PaymentLedger.StateAsync(db, subject, booking.Total, ct);
            if (before.Open == 0)
            {
                return BookingResult.Fail(BookingProblemCode.AlreadyPaid);
            }

            if (await WalletProblemAsync(db, booking.UserId, ct) is { } empty)
            {
                return new BookingResult([empty]);
            }

            paid = await WalletLedger.PayAsync(db, booking.UserId, subject, before.Open, actorId, clock.UtcNow, ct);
            sync = await PaymentLedger.SyncAsync(db, subject, booking.Total, actorId, clock.UtcNow, ct, before: before);
            AddPaymentHistory(db, id, actorId, sync);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            confirmed = [.. db.Confirmed];
        }

        await WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), [new WalletMove(booking.UserId!, WalletTransactionKind.Payment, paid)], ct);
        if (sync.StatusChanged)
        {
            await RecordPaymentAsync(actor, booking, sync.After.Status, ct);
        }

        await NotifyConfirmedAsync(confirmed, actor, actorId, ct);

        return new BookingResult([], id);
    }

    /// <summary>
    /// Refunds the manual payments of cancelled booking <paramref name="id"/> to the wallet of its user ("Manage wallets"); afterwards it has
    /// none left to refund.
    /// </summary>
    public async Task<BookingResult> RefundToWalletAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        if (!await MayManageWalletsAsync(actorId, ct))
        {
            return BookingResult.Fail(BookingProblemCode.NotAllowed);
        }

        Booking booking;
        PaymentSync sync;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded?.UserId is null)
            {
                return BookingResult.Fail(BookingProblemCode.BookingNotFound);
            }

            if (!loaded.IsCancelled)
            {
                return BookingResult.Fail(BookingProblemCode.NotCancelled);
            }

            booking = loaded;
            var subject = PaymentSubject.Booking(id);
            var before = await PaymentLedger.StateAsync(db, subject, booking.Total, ct);
            if (before.Manual <= 0 || booking.BudgetId is not null)
            {
                return BookingResult.Fail(BookingProblemCode.NothingToRefund);
            }

            await WalletLedger.RefundAsync(db, booking.UserId!, subject, before.Manual, actorId, clock.UtcNow, ofManualPayment: true, ct);
            var latest = await PaymentLedger.LatestAsync(db, subject, ct);
            sync = await PaymentLedger.SyncAsync(db, subject, booking.Total, actorId, clock.UtcNow, ct, manual: 0m, details: latest?.Details,
                setDetails: true, before: before);
            AddPaymentHistory(db, id, actorId, sync);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await RecordWalletAsync(actor, [new WalletMove(booking.UserId!, WalletTransactionKind.Refund, before.Manual)], ct);
        }

        if (sync.StatusChanged)
        {
            await RecordPaymentAsync(actor, booking, sync.After.Status, ct);
        }

        return new BookingResult([], id);
    }

    private Task RecordWalletAsync(ClaimsPrincipal actor, IReadOnlyCollection<WalletMove> moves, CancellationToken ct) =>
        WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), moves, ct);

    /// <summary>Administrators hold every permission, so the permission check covers them.</summary>
    private Task<bool> MayManageWalletsAsync(string userId, CancellationToken ct) =>
        permissions.HasPermissionAsync(userId, Permissions.ManageWallets, ct);

    /// <summary>Why booking <paramref name="booking"/> takes no payment: cancelled, total 0 or charged to a budget.</summary>
    private static BookingProblemCode? PaymentProblem(Booking booking) => booking switch
    {
        { IsCancelled: true } => BookingProblemCode.Cancelled,
        { Total: <= 0 } => BookingProblemCode.NoPayment,
        { BudgetId: not null } => BookingProblemCode.ChargedToBudget,
        _ => null,
    };

    /// <summary>"Wallet: balance too low" if the wallet of <paramref name="userId"/> is empty.</summary>
    private static async Task<BookingProblem?> WalletProblemAsync(ApplicationDbContext db, string userId, CancellationToken ct)
    {
        var balance = await WalletLedger.BalanceAsync(db, userId, ct);
        return balance > 0 ? null : new BookingProblem(BookingProblemCode.WalletBalanceTooLow, Field: BookingFields.Payment, Amount: balance);
    }

    private void AddPaymentHistory(ApplicationDbContext db, int id, string actorId, PaymentSync sync)
    {
        if (sync.Changes is { Count: > 0 } changes)
        {
            db.BookingChanges.Add(Entry(id, actorId, BookingChangeKind.Changed, changes));
        }
    }

    /// <summary>
    /// After a new booking was saved in the caller's transaction: pays from the wallet when asked for. Returns the transaction to record.
    /// </summary>
    private async Task<WalletMove?> PayNewBookingAsync(ApplicationDbContext db, Booking booking, bool useWallet, string actorId, CancellationToken ct)
    {
        if (!useWallet || PaymentProblem(booking) is not null || booking.UserId is null)
        {
            return null;
        }

        var subject = PaymentSubject.Booking(booking.Id);
        var paid = await WalletLedger.PayAsync(db, booking.UserId, subject, booking.Total, actorId, clock.UtcNow, ct);
        await PaymentLedger.SyncAsync(db, subject, booking.Total, actorId, clock.UtcNow, ct, before: PaymentState.None);
        return paid > 0 ? new WalletMove(booking.UserId, WalletTransactionKind.Payment, paid) : null;
    }

    /// <summary>What a change does to the payments of a booking; nothing if all values are 0 and <see cref="Pay"/> is false.</summary>
    private sealed record WalletSettlement(decimal RefundWallet, decimal RefundManual, bool Pay)
    {
        public bool Any => RefundWallet > 0 || RefundManual > 0 || Pay;
    }

    /// <summary>
    /// Payments to settle when <paramref name="booking"/> (already changed in memory) had <paramref name="before"/>: choosing a budget refunds all
    /// payments, turning off "Use wallet balance" the wallet part; an excess over a lower total goes back to the wallet, the wallet part first;
    /// with "Use wallet balance" on, the wallet pays the open amount as far as its balance allows.
    /// </summary>
    private static WalletSettlement Settle(Booking booking, PaymentState before, bool useWallet)
    {
        if (booking.BudgetId is not null)
        {
            // The budget pays the whole total: wallet and manual payments go back to the wallet.
            return new WalletSettlement(before.Wallet, before.Manual, false);
        }

        if (!useWallet)
        {
            var (_, fromManual) = PaymentRules.Excess(booking.Total, 0m, before.Manual);
            return new WalletSettlement(before.Wallet, fromManual, false);
        }

        var (fromWallet, manualExcess) = PaymentRules.Excess(booking.Total, before.Wallet, before.Manual);
        return new WalletSettlement(fromWallet, manualExcess, booking.Total > before.Wallet + before.Manual);
    }

    /// <summary>Carries out <paramref name="settlement"/> in the caller's transaction after the change was saved; returns the transactions.</summary>
    private async Task<(List<WalletMove> Moves, PaymentSync? Sync)> ApplySettlementAsync(ApplicationDbContext db, Booking booking,
        PaymentState before, WalletSettlement settlement, string actorId, CancellationToken ct)
    {
        var moves = new List<WalletMove>();
        if (booking.UserId is not { } userId)
        {
            return (moves, null);
        }

        var subject = PaymentSubject.Booking(booking.Id);
        var at = clock.UtcNow;
        if (settlement.RefundWallet > 0)
        {
            await WalletLedger.RefundAsync(db, userId, subject, settlement.RefundWallet, actorId, at, ofManualPayment: false, ct);
            moves.Add(new WalletMove(userId, WalletTransactionKind.Refund, settlement.RefundWallet));
        }

        if (settlement.RefundManual > 0)
        {
            await WalletLedger.RefundAsync(db, userId, subject, settlement.RefundManual, actorId, at, ofManualPayment: true, ct);
            moves.Add(new WalletMove(userId, WalletTransactionKind.Refund, settlement.RefundManual));
        }

        if (settlement.Pay)
        {
            var paid = await WalletLedger.PayAsync(db, userId, subject, booking.Total - before.Wallet - before.Manual, actorId, at, ct);
            if (paid > 0)
            {
                moves.Add(new WalletMove(userId, WalletTransactionKind.Payment, paid));
            }
        }

        if (booking.BudgetId is not null)
        {
            return (moves, null);
        }

        var latest = await PaymentLedger.LatestAsync(db, subject, ct);
        var sync = await PaymentLedger.SyncAsync(db, subject, booking.Total, actorId, at, ct,
            manual: before.Manual - settlement.RefundManual, details: latest?.Details, setDetails: true, before: before);
        return (moves, sync);
    }
}
