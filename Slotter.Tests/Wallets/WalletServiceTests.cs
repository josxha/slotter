using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Tests.Bookings;
using Slotter.Users;
using Slotter.Wallets;

namespace Slotter.Tests.Wallets;

public sealed class WalletServiceTests : BookingTestBase
{
    private static readonly IReadOnlyDictionary<string, string?> NoAnswers = new Dictionary<string, string?>();

    private readonly WalletService _wallets;
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;
    private ApplicationUser _office = null!;
    private int _laser;

    public WalletServiceTests()
    {
        _wallets = Scope.ServiceProvider.GetRequiredService<WalletService>();
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private async Task SetUpAsync()
    {
        await InitAsync();
        _office = await F.CreateUserAsync("office");
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Office", [Permissions.ManageWallets, Permissions.BookForOthers, Permissions.ViewBookings])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, _office.Id)).Succeeded);
        // 12.00 per hour.
        _laser = await CreateResourceAsync("Laser cutter", r => r.Price = 12m);
    }

    private async Task CreditAsync(ApplicationUser user, decimal amount)
    {
        var result = await _wallets.CreditAsync(P(_office), user.Id, amount, "Cash top-up");
        Assert.True(result.Succeeded, result.Problem?.ToString());
    }

    private async Task<decimal> BalanceAsync(ApplicationUser user) => await _wallets.BalanceAsync(user.Id);

    private BookingRequest Booking(ApplicationUser user, int hours = 1, bool useWallet = true, string start = "13:00") =>
        new(user.Id, At(Monday, start), At(Monday, start).AddHours(hours), _laser, [], UseWallet: useWallet);

    private async Task<BookingPayment> PaymentAsync(int bookingId, ApplicationUser? viewer = null) =>
        (await Bookings.GetAsync(P(viewer ?? _office), bookingId))!.Payment!;

    private async Task<int> EventAsync(decimal fee = 20m, int? places = null) =>
        (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            places, fee, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await query(db);
    }

    [Fact]
    public async Task Staff_credit_and_debit_with_reason_and_balance_stays_at_or_above_zero()
    {
        await SetUpAsync();
        Assert.Equal(0m, await BalanceAsync(Jdoe));
        Assert.False(await _wallets.HasTransactionsAsync(Jdoe.Id));

        await CreditAsync(Jdoe, 50m);
        Assert.Equal(new WalletResult(null, 40m), await _wallets.DebitAsync(P(_office), Jdoe.Id, 10m, "Payout"));
        Assert.Equal(new WalletResult(WalletProblemCode.BalanceTooLow, 40m), await _wallets.DebitAsync(P(_office), Jdoe.Id, 40.01m, "Payout"));
        Assert.Equal(WalletProblemCode.AmountInvalid, (await _wallets.CreditAsync(P(_office), Jdoe.Id, 0m, "x")).Problem);
        Assert.Equal(WalletProblemCode.AmountInvalid, (await _wallets.CreditAsync(P(_office), Jdoe.Id, 1.005m, "x")).Problem);
        Assert.Equal(WalletProblemCode.ReasonRequired, (await _wallets.CreditAsync(P(_office), Jdoe.Id, 1m, " ")).Problem);
        Assert.Equal(WalletProblemCode.ReasonTooLong, (await _wallets.CreditAsync(P(_office), Jdoe.Id, 1m, new string('x', 201))).Problem);
        Assert.Equal(WalletProblemCode.NotFound, (await _wallets.CreditAsync(P(_office), "missing", 1m, "x")).Problem);
        Assert.Equal(WalletProblemCode.NotAllowed, (await _wallets.CreditAsync(P(Jdoe), Jdoe.Id, 50m, "Gift")).Problem);

        var wallet = (await _wallets.GetAsync(P(Jdoe)))!;
        Assert.Equal(40m, wallet.Balance);
        Assert.Equal([WalletTransactionKind.Debit, WalletTransactionKind.Credit], wallet.Transactions.Select(t => t.Kind));
        Assert.Equal([-10m, 50m], wallet.Transactions.Select(t => t.Signed));
        Assert.Equal(("office", "Cash top-up"), (wallet.Transactions[1].By!.UserName, wallet.Transactions[1].Reason));
        Assert.True(await _wallets.HasTransactionsAsync(Jdoe.Id));

        var events = await F.EventsAsync();
        var credited = Assert.Single(events, e => e.Type == EventTypes.Wallets.Credited);
        Assert.Equal(("office", "jdoe", "50.00"), (credited.ActorName, credited.SubjectName, credited.Details[EventDetailKeys.Amount]));
        Assert.Single(events, e => e.Type == EventTypes.Wallets.Debited);
    }

    [Fact]
    public async Task Concurrent_debits_cannot_overdraw()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 10m);
        var services = Enumerable.Range(0, 4).Select(_ => F.Services.CreateScope().ServiceProvider.GetRequiredService<WalletService>()).ToList();

        var results = await Task.WhenAll(services.Select(s => s.DebitAsync(P(_office), Jdoe.Id, 4m, "Payout")));

        Assert.Equal(2, results.Count(r => r.Succeeded));
        Assert.Equal(2m, await BalanceAsync(Jdoe));
    }

    [Fact]
    public async Task Own_wallet_for_everyone_and_others_only_with_permission()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 15m);
        await CreditAsync(Anna, 5m);
        await _wallets.DebitAsync(P(_office), Anna.Id, 5m, "Payout");

        Assert.NotNull(await _wallets.GetAsync(P(Ben)));
        Assert.Null(await _wallets.GetAsync(P(Ben), Jdoe.Id));
        Assert.Null(await _wallets.GetAsync(P(_office), "missing"));
        Assert.Equal(15m, (await _wallets.GetAsync(P(_office), Jdoe.Id))!.Balance);

        Assert.Equal(["jdoe"], (await _wallets.ListAsync(P(_office), null)).Select(i => i.User.UserName));
        Assert.Equal(["anna"], (await _wallets.ListAsync(P(_office), "anna")).Select(i => i.User.UserName));
        Assert.Empty(await _wallets.ListAsync(P(Jdoe), null));
        Assert.False(await _wallets.CanManageAsync(P(Jdoe)));
    }

    [Fact]
    public async Task Booking_paid_from_the_wallet_completely_or_partly()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 20m);

        var full = await BookAsync(Jdoe, Booking(Jdoe));
        Assert.Equal(new BookingPayment(PaymentStatus.Paid, (await PaymentAsync(full)).At, (await PaymentAsync(full)).By, null, 12m, 0m, 0m),
            await PaymentAsync(full));
        Assert.Equal(8m, await BalanceAsync(Jdoe));

        var part = await BookAsync(Jdoe, Booking(Jdoe, start: "15:00"));
        var payment = await PaymentAsync(part);
        Assert.Equal((PaymentStatus.NotPaid, 8m, 4m), (payment.Status, payment.Wallet, payment.Open));
        Assert.Equal(0m, await BalanceAsync(Jdoe));

        var empty = await Bookings.CreateAsync(P(Jdoe), Booking(Jdoe, start: "17:00"));
        var problem = Assert.Single(empty.Problems);
        Assert.Equal((BookingProblemCode.WalletBalanceTooLow, 0m), (problem.Code, problem.Amount));
        Assert.Equal(BookingProblemCode.WalletBalanceTooLow, Assert.Single((await Bookings.CheckAsync(P(Jdoe), Booking(Jdoe, start: "17:00"))).Problems).Code);

        var wallet = (await _wallets.GetAsync(P(Jdoe)))!;
        Assert.Equal([part, full], wallet.Transactions.Where(t => t.Kind == WalletTransactionKind.Payment).Select(t => t.BookingId!.Value));
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Wallets.Payment));

        var list = (await Bookings.GetAllAsync(P(Assistant), new BookingFilter(Payment: PaymentStatus.NotPaid), 0, 10))!;
        Assert.Equal(4m, Assert.Single(list.Items).Open);
        var fromWallet = (await Bookings.GetAllAsync(P(Assistant), new BookingFilter(PaidFromWallet: true), 0, 10))!;
        Assert.Equal([full, part], fromWallet.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Pay_later_from_the_wallet_and_rest_marked_paid_with_details()
    {
        await SetUpAsync();
        var id = await BookAsync(Jdoe, Booking(Jdoe, useWallet: false));
        var details = (await Bookings.GetAsync(P(Jdoe), id))!;
        Assert.False(details.CanPayFromWallet);
        Assert.Equal(BookingProblemCode.WalletBalanceTooLow, Assert.Single((await Bookings.PayFromWalletAsync(P(Jdoe), id)).Problems).Code);

        await CreditAsync(Jdoe, 8m);
        Assert.True((await Bookings.GetAsync(P(Jdoe), id))!.CanPayFromWallet);
        Assert.Equal(BookingProblemCode.BookingNotFound, Assert.Single((await Bookings.PayFromWalletAsync(P(Anna), id)).Problems).Code);
        Assert.True((await Bookings.PayFromWalletAsync(P(Jdoe), id)).Succeeded);
        Assert.Equal((PaymentStatus.NotPaid, 8m, 4m), ((await PaymentAsync(id)).Status, (await PaymentAsync(id)).Wallet, (await PaymentAsync(id)).Open));

        Assert.Equal(BookingProblemCode.PaymentDetailsTooLong,
            Assert.Single((await Bookings.SetPaidAsync(P(Assistant), id, true, details: new string('x', 201))).Problems).Code);
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, true, details: " Receipt 1042 ")).Succeeded);
        var paid = await PaymentAsync(id);
        Assert.Equal((PaymentStatus.Paid, 8m, 4m, 0m, "Receipt 1042"), (paid.Status, paid.Wallet, paid.Manual, paid.Open, paid.Details));
        Assert.Null((await PaymentAsync(id, Jdoe)).Details);
        Assert.Equal(BookingProblemCode.AlreadyPaid, Assert.Single((await Bookings.PayFromWalletAsync(P(Jdoe), id)).Problems).Code);

        var history = (await Bookings.GetAsync(P(Assistant), id))!.History;
        Assert.Contains(history, h => h.Fields.Any(f => f.Field == BookingFields.PaymentDetails && f.After.SequenceEqual(["Receipt 1042"])));
        Assert.Contains(history, h => h.Fields.Any(f => f.Field == BookingFields.PaymentWallet && f.After.SequenceEqual(["8.00"])));

        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, false)).Succeeded);
        var unpaid = await PaymentAsync(id);
        Assert.Equal((PaymentStatus.NotPaid, 8m, 0m, 4m, null), (unpaid.Status, unpaid.Wallet, unpaid.Manual, unpaid.Open, unpaid.Details));
        // Again: nothing manual left to remove.
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, false)).Succeeded);
    }

    [Fact]
    public async Task Cancelling_refunds_the_wallet_part_and_staff_refund_the_manual_part_once()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 8m);
        var id = await BookAsync(Jdoe, Booking(Jdoe));
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, true)).Succeeded);
        Assert.Equal(BookingProblemCode.NotCancelled, Assert.Single((await Bookings.RefundToWalletAsync(P(_office), id)).Problems).Code);

        Assert.True((await Bookings.CancelAsync(P(Assistant), id)).Succeeded);

        Assert.Equal(8m, await BalanceAsync(Jdoe));
        var payment = await PaymentAsync(id);
        Assert.Equal((0m, 4m, 8m), (payment.Wallet, payment.Manual, payment.Refunded));
        var refund = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Wallets.Refund);
        Assert.Equal(("assistant", "jdoe", "8.00"), (refund.ActorName, refund.SubjectName, refund.Details[EventDetailKeys.Amount]));
        Assert.True((await Bookings.GetAsync(P(_office), id))!.CanRefundToWallet);
        Assert.False((await Bookings.GetAsync(P(Assistant), id))!.CanRefundToWallet);

        Assert.Equal(BookingProblemCode.NotAllowed, Assert.Single((await Bookings.RefundToWalletAsync(P(Assistant), id)).Problems).Code);
        Assert.True((await Bookings.RefundToWalletAsync(P(_office), id)).Succeeded);
        Assert.Equal(12m, await BalanceAsync(Jdoe));
        Assert.Equal((0m, 12m), ((await PaymentAsync(id)).Manual, (await PaymentAsync(id)).Refunded));
        Assert.Equal(BookingProblemCode.NothingToRefund, Assert.Single((await Bookings.RefundToWalletAsync(P(_office), id)).Problems).Code);
        Assert.Equal(BookingProblemCode.BookingNotFound, Assert.Single((await Bookings.RefundToWalletAsync(P(_office), 9999)).Problems).Code);
    }

    [Fact]
    public async Task Changing_a_booking_refunds_the_excess_and_the_wallet_pays_a_higher_total()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 30m);
        var id = await BookAsync(Jdoe, Booking(Jdoe, hours: 2));
        Assert.Equal(6m, await BalanceAsync(Jdoe));

        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 1))).Succeeded);
        Assert.Equal(18m, await BalanceAsync(Jdoe));
        Assert.Equal((PaymentStatus.Paid, 12m), ((await PaymentAsync(id)).Status, (await PaymentAsync(id)).Wallet));

        // "Use wallet balance" stays on: the wallet pays the higher total as far as the balance allows.
        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 3))).Succeeded);
        var longer = await PaymentAsync(id);
        Assert.Equal((PaymentStatus.NotPaid, 30m, 6m), (longer.Status, longer.Wallet, longer.Open));
        Assert.Equal(0m, await BalanceAsync(Jdoe));

        // An empty wallet does not block a change of a booking already paid from it; the rest stays open.
        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 4))).Succeeded);
        Assert.Equal((30m, 18m), ((await PaymentAsync(id)).Wallet, (await PaymentAsync(id)).Open));

        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 3, useWallet: false))).Succeeded);
        Assert.Equal(30m, await BalanceAsync(Jdoe));
        Assert.Equal(0m, (await PaymentAsync(id)).Wallet);

        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 2))).Succeeded);
        Assert.Equal((PaymentStatus.Paid, 24m), ((await PaymentAsync(id)).Status, (await PaymentAsync(id)).Wallet));
        Assert.Equal(6m, await BalanceAsync(Jdoe));

        // Paid manually: a lower total also refunds the manual excess to the wallet.
        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 2, useWallet: false))).Succeeded);
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, true)).Succeeded);
        Assert.True((await ChangeAsync(Assistant, id, Booking(Jdoe, hours: 1, useWallet: false))).Succeeded);
        var manual = await PaymentAsync(id);
        Assert.Equal((PaymentStatus.Paid, 0m, 12m), (manual.Status, manual.Wallet, manual.Manual));
        Assert.Equal(42m, await BalanceAsync(Jdoe));
    }

    [Fact]
    public async Task Registration_pays_from_the_wallet_and_cancelled_event_refunds()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 15m);
        var ev = await EventAsync();

        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(null, null, true))).Succeeded);
        var own = (await _registrations.GetPageAsync(P(Jdoe), ev))!;
        Assert.Equal(new PaymentState(PaymentStatus.NotPaid, 15m, 0m, 5m), own.Own!.Payment);
        Assert.Equal(0m, own.WalletBalance);
        var problem = Assert.Single((await _registrations.PayFromWalletAsync(P(Jdoe), ev)).Problems);
        Assert.Equal((RegistrationProblemCode.Wallet, BookingProblemCode.WalletBalanceTooLow), (problem.Code, problem.Detail!.Code));

        var participant = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();
        Assert.Equal(RegistrationProblemCode.PaymentDetailsTooLong,
            Assert.Single((await _registrations.SetPaidAsync(Admin, participant.RegistrationId, true, details: new string('x', 201))).Problems).Code);
        Assert.True((await _registrations.SetPaidAsync(Admin, participant.RegistrationId, true, details: "Card 7731")).Succeeded);
        participant = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();
        Assert.Equal((new PaymentState(PaymentStatus.Paid, 15m, 5m, 0m), "Card 7731"), (participant.Payment, participant.PaymentDetails));
        Assert.NotNull(participant.PaidAt);
        Assert.Equal(RegistrationProblemCode.AlreadyPaid, Assert.Single((await _registrations.PayFromWalletAsync(P(Jdoe), ev)).Problems).Code);

        var summary = (await _events.GetAsync(Admin, ev))!;
        Assert.True((await _events.CancelAsync(Admin, ev, summary.ChangedAt, "Ill")).Succeeded);

        Assert.Equal(15m, await BalanceAsync(Jdoe));
        var refund = Assert.Single((await _wallets.GetAsync(P(Jdoe)))!.Transactions, t => t.Kind == WalletTransactionKind.Refund);
        Assert.Equal((15m, ev), (refund.Amount, refund.Event!.Id));

        participant = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();
        Assert.Equal((5m, 15m), (participant.Payment.Manual, participant.Refunded));
        Assert.Equal(RegistrationProblemCode.NotAllowed, Assert.Single((await _registrations.RefundToWalletAsync(P(Assistant), participant.RegistrationId)).Problems).Code);
        Assert.True((await _registrations.RefundToWalletAsync(P(_office), participant.RegistrationId)).Succeeded);
        Assert.Equal(20m, await BalanceAsync(Jdoe));
        Assert.Equal(RegistrationProblemCode.NothingToRefund,
            Assert.Single((await _registrations.RefundToWalletAsync(P(_office), participant.RegistrationId)).Problems).Code);
    }

    [Fact]
    public async Task Waiting_list_pays_at_joining_and_refunds_when_waiting_in_vain()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 25m);
        var ev = await EventAsync(places: 1);
        Assert.True((await _registrations.RegisterAsync(P(Anna), ev, NoAnswers, true)).Succeeded);
        Assert.True((await _registrations.JoinWaitingListAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(null, null, true))).Succeeded);
        Assert.Equal(5m, await BalanceAsync(Jdoe));
        var anna = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single(p => p.User!.UserName == "anna");
        Assert.Equal(RegistrationProblemCode.NotCancelled, Assert.Single((await _registrations.RefundToWalletAsync(P(_office), anna.RegistrationId)).Problems).Code);

        F.Time.SetLocal(At(Monday.AddDays(1), "13:00"));
        await _registrations.ProcessAsync();

        Assert.Equal(25m, await BalanceAsync(Jdoe));
        Assert.Equal(EventRegistrationStatus.WaitingEnded, (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Status);
    }

    [Fact]
    public async Task Registering_again_starts_unpaid_and_pays_later_from_the_wallet()
    {
        await SetUpAsync();
        var ev = await EventAsync();
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        var id = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single().RegistrationId;
        Assert.True((await _registrations.SetPaidAsync(Admin, id, true)).Succeeded);
        Assert.True((await _registrations.CancelOwnAsync(P(Jdoe), ev)).Succeeded);
        Assert.Equal(RegistrationProblemCode.NotFound, Assert.Single((await _registrations.PayFromWalletAsync(P(Jdoe), ev)).Problems).Code);

        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        Assert.Equal(new PaymentState(PaymentStatus.NotPaid, 0m, 0m, 20m), (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Payment);

        await CreditAsync(Jdoe, 30m);
        Assert.True((await _registrations.PayFromWalletAsync(P(Jdoe), ev)).Succeeded);
        Assert.Equal(PaymentStatus.Paid, (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Payment.Status);
        Assert.Equal(10m, await BalanceAsync(Jdoe));
        Assert.True((await _registrations.SetPaidAsync(Admin, id, false)).Succeeded);
        Assert.Equal(PaymentStatus.Paid, (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Payment.Status);
    }

    [Fact]
    public async Task Deleting_an_account_deletes_its_wallet_and_keeps_payments_of_others()
    {
        await SetUpAsync();
        await CreditAsync(Ben, 15m);
        await CreditAsync(Jdoe, 12m);
        var booking = await BookAsync(Jdoe, Booking(Jdoe));

        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();
        Assert.True((await users.DeleteAsync(Admin, Ben.Id, deleteOwnedData: false)).Succeeded);
        Assert.True((await users.DeleteAsync(Admin, _office.Id, deleteOwnedData: false)).Succeeded);

        Assert.False(await DbAsync(db => db.WalletTransactions.AnyAsync(t => t.UserId == Ben.Id)));
        Assert.Null(await DbAsync(db => db.WalletTransactions.Where(t => t.UserId == Jdoe.Id && t.Kind == WalletTransactionKind.Credit)
            .Select(t => t.ById).SingleAsync()));
        Assert.Equal(PaymentStatus.Paid, (await PaymentAsync(booking, AdminUser)).Status);

        // The wallet part is kept on the payment: deleting the booker keeps the started booking paid.
        F.Time.SetLocal(At(Monday, "15:00"));
        Assert.True((await users.DeleteAsync(Admin, Jdoe.Id, deleteOwnedData: false)).Succeeded);
        var kept = await PaymentAsync(booking, AdminUser);
        Assert.Equal((PaymentStatus.Paid, 12m, 0m), (kept.Status, kept.Wallet, kept.Open));
    }

    [Fact]
    public async Task Choosing_a_budget_refunds_wallet_and_manual_payments()
    {
        await SetUpAsync();
        var budgets = Scope.ServiceProvider.GetRequiredService<Slotter.Budgets.BudgetService>();
        var budget = (await budgets.CreateAsync(Admin, new Slotter.Budgets.BudgetInput("Drone prototype", null, Jdoe.Id, [Jdoe.Id], 500m,
            DateOnly.FromDateTime(Monday), DateOnly.FromDateTime(Monday.AddMonths(6)), false, Slotter.Budgets.BudgetPurposeMode.None))).Id!.Value;
        await CreditAsync(Jdoe, 5m);
        var id = await BookAsync(Jdoe, Booking(Jdoe));
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, true, details: "Card 7731")).Succeeded);
        Assert.Equal((5m, 7m), ((await PaymentAsync(id)).Wallet, (await PaymentAsync(id)).Manual));

        var changed = await ChangeAsync(Assistant, id, Booking(Jdoe) with { BudgetId = budget });
        Assert.True(changed.Succeeded, string.Join(", ", changed.Problems));

        Assert.Equal(12m, await BalanceAsync(Jdoe));
        var payment = await PaymentAsync(id);
        Assert.Equal((PaymentStatus.Paid, "Drone prototype", 0m), (payment.Status, payment.Budget, payment.Open));
    }

    [Fact]
    public async Task Registering_again_shows_only_refunds_of_the_current_registration()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 20m);
        var ev = await EventAsync();
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(null, null, true))).Succeeded);
        F.Time.Advance(TimeSpan.FromMinutes(5));
        Assert.True((await _registrations.CancelOwnAsync(P(Jdoe), ev)).Succeeded);
        Assert.Equal(20m, (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Refunded);

        F.Time.Advance(TimeSpan.FromMinutes(5));
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        Assert.Equal(0m, (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Refunded);
        Assert.Equal(0m, (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single().Refunded);
    }
}
