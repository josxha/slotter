using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Budgets;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Users;
using Slotter.Wallets;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Wallets through <see cref="WalletService"/>, payments and refunds through <see cref="BookingService"/>,
/// <see cref="EventRegistrationService"/> and <see cref="EventService"/>. Today is Monday 2030-01-14 09:00. A booking "with total X" books
/// "Laser cutter" (12.00 per hour) for as many half hours as X needs, from 12:00; later bookings follow from 15:00. "office" holds
/// "Manage wallets" and "View bookings", "assistant" "Book for others" and "View bookings". Staff credit wallets as "office".
/// </summary>
[Binding]
[Scope(Feature = "wallets")]
public sealed class WalletSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Laser = "Laser cutter";
    private const decimal PerHour = 12m;

    private WalletResult? _walletResult;
    private BookingResult? _bookingResult;
    private int? _booking;
    private int? _event;
    private decimal _before;
    private IReadOnlyList<string>? _offered;
    private WalletView? _viewed;
    private DateTime _next;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            string[] permissions = userName switch
            {
                "office" => [Permissions.ManageWallets, Permissions.ViewBookings],
                "assistant" => [Permissions.BookForOthers, Permissions.ViewBookings],
                _ => [Permissions.BookResources],
            };
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private static decimal Amount(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private async Task<decimal> BalanceAsync(string userName) =>
        await driver.WithAsync<WalletService, decimal>(async s => await s.BalanceAsync(await UserAsync(userName)));

    private async Task CreditAsync(string userName, decimal amount)
    {
        var userId = await UserAsync(userName);
        await UserAsync("office");
        var result = await driver.WithAsync<WalletService, WalletResult>(s => s.CreditAsync(driver.Principal("office"), userId, amount, "Cash top-up"));
        Assert.True(result.Succeeded, result.Problem?.ToString());
    }

    private async Task SetBalanceAsync(string userName, decimal balance)
    {
        await UserAsync(userName);
        var current = await BalanceAsync(userName);
        if (balance > current)
        {
            await CreditAsync(userName, balance - current);
        }

        Assert.Equal(balance, await BalanceAsync(userName));
    }

    private async Task<WalletView> WalletAsync(string userName)
    {
        var userId = await UserAsync(userName);
        var admin = await driver.AdministratorAsync();
        return (await driver.WithAsync<WalletService, WalletView?>(s => s.GetAsync(admin, userId)))!;
    }

    private async Task EnsureLaserAsync()
    {
        if (!driver.ResourceNames.Contains(Laser))
        {
            await driver.CreateResourceAsync(Laser, configure: r =>
            {
                r.Price = PerHour;
                r.PriceUnit = Slotter.Bookables.PriceUnit.Hour;
                // Totals such as 20.00 need 100 minutes.
                r.SlotMinutes = 10;
            });
        }
    }

    private DateTime NextStart() => _next = _next == default ? driver.Day(0, 12) : driver.Day(0, 15);

    private BookingRequest Request(string userName, DateTime start, decimal total, bool useWallet) =>
        new(driver.User(userName).Id, start, start.AddHours((double)(total / PerHour)), driver.Resource(Laser), [], null, UseWallet: useWallet);

    private async Task<BookingResult> BookAsync(string userName, decimal total, bool useWallet)
    {
        await UserAsync(userName);
        await EnsureLaserAsync();
        var request = Request(userName, NextStart(), total, useWallet);
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
        if (_bookingResult.Succeeded)
        {
            _booking = _bookingResult.Id;
        }

        return _bookingResult;
    }

    private async Task<int> BookedAsync(string userName, decimal total, bool useWallet)
    {
        var result = await BookAsync(userName, total, useWallet);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Amount}")));
        return result.Id!.Value;
    }

    private async Task<BookingPayment> PaymentAsync()
    {
        var admin = await driver.AdministratorAsync();
        return (await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(admin, _booking!.Value)))!.Payment!;
    }

    private async Task MarkPaidAsync()
    {
        await UserAsync("assistant");
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(driver.Principal("assistant"), _booking!.Value, true));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task CancelBookingAsync()
    {
        await UserAsync("assistant");
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CancelAsync(driver.Principal("assistant"), _booking!.Value));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task ChangeTotalAsync(string actor, decimal total)
    {
        await UserAsync(actor);
        var admin = await driver.AdministratorAsync();
        var details = (await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(admin, _booking!.Value)))!;
        var request = Request("jdoe", details.Booking.Start, total, useWallet: true);
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.ChangeAsync(driver.Principal(actor), _booking!.Value, details.Booking.ChangedAt, request));
        Assert.True(_bookingResult.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => p.Code)));
    }

    private void ExpectWalletRejected(WalletProblemCode? code = null)
    {
        Assert.NotNull(_walletResult);
        Assert.False(_walletResult.Succeeded, "The transaction was saved.");
        if (code is not null)
        {
            Assert.Equal(code, _walletResult.Problem);
        }
    }

    /// <summary>A workshop Tuesday 13:00–15:00 with fee <paramref name="fee"/> and <paramref name="places"/> places.</summary>
    private async Task<int> WorkshopAsync(decimal fee, int? places = null) =>
        (_event = await driver.CreateEventAsync(new EventInput("Workshop", null, driver.Day(1, 13), driver.Day(1, 15), places, fee,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true)))).Value;

    private async Task<EventRegistration> RegistrationAsync(string userName)
    {
        var id = driver.User(userName).Id;
        await using var db = await driver.DbAsync();
        return await db.EventRegistrations.AsNoTracking().SingleAsync(r => r.EventId == _event && r.UserId == id);
    }

    private async Task EnterAsync(string userName, bool waitingList, bool useWallet = true)
    {
        await UserAsync(userName);
        var charge = new RegistrationCharge(null, null, useWallet);
        var answers = new Dictionary<string, string?>();
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => waitingList
            ? s.JoinWaitingListAsync(driver.Principal(userName), _event!.Value, answers, true, charge)
            : s.RegisterAsync(driver.Principal(userName), _event!.Value, answers, true, charge));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail?.Code}")));
    }

    // --- Permission and balance ---

    [When(@"^an authorized user opens the permission selection of a role$")]
    public void OpensSelection() => _offered = Permissions.Categories.Single(c => c.Key == "Wallets").Permissions;

    [Then(@"^the category ""Wallets"" offers ""([^""]+)""$")]
    public void CategoryOffers(string permission)
    {
        Assert.Equal("Wallets", SlotterDriver.TextIn("en", "PermissionCategory_Wallets"));
        Assert.Equal([SlotterDriver.Permission(permission)], _offered);
    }

    [When(@"^""(\w+)"" signs in for the first time$")]
    public Task SignsIn(string userName) => UserAsync(userName);

    [Then(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d) and no transactions$")]
    public async Task EmptyWallet(string userName, string balance)
    {
        var wallet = await WalletAsync(userName);
        Assert.Equal(Amount(balance), wallet.Balance);
        Assert.Empty(wallet.Transactions);
    }

    [Given(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d)$")]
    [Given(@"^""(\w+)"" has a wallet with balance (\d+\.\d\d)$")]
    public Task HasBalance(string userName, string balance) => SetBalanceAsync(userName, Amount(balance));

    [When(@"^""(\w+)"" debits (\d+\.\d\d) from the wallet of ""(\w+)"" with reason ""([^""]+)""$")]
    public async Task Debits(string actor, string amount, string userName, string reason)
    {
        await UserAsync(actor);
        var userId = await UserAsync(userName);
        _walletResult = await driver.WithAsync<WalletService, WalletResult>(s => s.DebitAsync(driver.Principal(actor), userId, Amount(amount), reason));
    }

    [When(@"^""(\w+)"" credits (\d+\.\d\d) to the wallet of ""(\w+)""$")]
    public Task CreditsWithoutReason(string actor, string amount, string userName) => Credits(actor, amount, userName, null);

    [When(@"^""(\w+)"" credits (\d+\.\d\d) to the wallet of ""(\w+)"" with reason ""([^""]+)""$")]
    public async Task Credits(string actor, string amount, string userName, string? reason)
    {
        await UserAsync(actor);
        var userId = await UserAsync(userName);
        _walletResult = await driver.WithAsync<WalletService, WalletResult>(s =>
            s.CreditAsync(driver.Principal(actor), userId, Amount(amount), string.IsNullOrEmpty(reason) ? "Cash top-up" : reason));
    }

    [When(@"^""(\w+)"" tries to credit (\d+\.\d\d) to the own wallet$")]
    public async Task CreditsOwn(string userName, string amount)
    {
        _before = await BalanceAsync(userName);
        await Credits(userName, amount, userName, null);
    }

    [Then(@"^the debit is rejected with ""Wallet: balance too low \(balance (\d+\.\d\d)\)""$")]
    public void DebitRejected(string balance)
    {
        ExpectWalletRejected(WalletProblemCode.BalanceTooLow);
        Assert.Equal(Amount(balance), _walletResult!.Balance);
        Assert.Equal($"Wallet: balance too low (balance {balance})", SlotterDriver.TextIn("en", "Wallet_Problem_BalanceTooLow").Replace("{0}", balance));
    }

    [Then(@"^the credit is rejected and the balance is unchanged$")]
    public async Task CreditRejected()
    {
        ExpectWalletRejected(WalletProblemCode.NotAllowed);
        Assert.Equal(_before, await BalanceAsync("jdoe"));
    }

    [Then(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d) and a transaction ""credit"" by ""(\w+)"" with reason ""([^""]+)""$")]
    public async Task HasCredit(string userName, string balance, string actor, string reason)
    {
        var wallet = await WalletAsync(userName);
        Assert.Equal(Amount(balance), wallet.Balance);
        var credit = Assert.Single(wallet.Transactions, t => t.Kind == WalletTransactionKind.Credit && t.Reason == reason);
        Assert.Equal(actor, credit.By!.UserName);
    }

    [Then(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d)$")]
    public async Task HasBalanceThen(string userName, string balance) => Assert.Equal(Amount(balance), await BalanceAsync(userName));

    [Then(@"^the event log contains ""wallet credited"" naming ""(\w+)"", ""(\w+)"" and (\d+\.\d\d)$")]
    public async Task CreditLogged(string actor, string userName, string amount)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Wallets && e.Type == EventTypes.Wallets.Credited
            && e.SubjectName == userName);
        Assert.Equal(actor, entry.ActorName);
        Assert.Equal(amount, entry.Details[EventDetailKeys.Amount]);
    }

    // --- Paying bookings ---

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d) and uses the wallet balance$")]
    [When(@"^""(\w+)"" books with total (\d+\.\d\d) and uses the wallet balance$")]
    public Task BooksWithWallet(string userName, string total) => BookedAsync(userName, Amount(total), true);

    [Then(@"^the wallet of ""(\w+)"" has a transaction ""payment"" of (\d+\.\d\d) linked to the booking and balance (\d+\.\d\d)$")]
    public async Task HasPayment(string userName, string amount, string balance)
    {
        var wallet = await WalletAsync(userName);
        var payment = Assert.Single(wallet.Transactions, t => t.Kind == WalletTransactionKind.Payment);
        Assert.Equal((Amount(amount), _booking), (payment.Amount, payment.BookingId));
        Assert.Equal(Amount(balance), wallet.Balance);
    }

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) that is ""not paid"" and the wallet has balance (\d+\.\d\d)$")]
    public async Task UnpaidBooking(string userName, string total, string balance)
    {
        await BookedAsync(userName, Amount(total), false);
        await SetBalanceAsync(userName, Amount(balance));
    }

    [When(@"^""(\w+)"" uses the wallet balance for the booking$")]
    public async Task PaysLater(string userName)
    {
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s => s.PayFromWalletAsync(driver.Principal(userName), _booking!.Value));
        Assert.True(_bookingResult.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => p.Code)));
    }

    [When(@"^""(\w+)"" tries to use the wallet balance for a booking$")]
    public Task TriesToPay(string userName) => BookAsync(userName, PerHour, true);

    [Then(@"^the payment is rejected with ""Wallet: balance too low \(balance (\d+\.\d\d)\)""$")]
    public void PaymentRejected(string balance)
    {
        Assert.NotNull(_bookingResult);
        Assert.False(_bookingResult.Succeeded, "The booking was saved.");
        var problem = Assert.Single(_bookingResult.Problems, p => p.Code == BookingProblemCode.WalletBalanceTooLow);
        Assert.Equal(Amount(balance), problem.Amount);
        Assert.Equal($"Wallet: balance too low (balance {balance})", service.Text(problem));
    }

    [Then(@"^the booking is ""paid"" from the wallet and the wallet has balance (\d+\.\d\d)$")]
    public async Task PaidFromWallet(string balance)
    {
        var payment = await PaymentAsync();
        Assert.Equal((PaymentStatus.Paid, 0m, 0m), (payment.Status, payment.Manual, payment.Open));
        Assert.True(payment.Wallet > 0m);
        Assert.Equal(Amount(balance), await BalanceAsync("jdoe"));
    }

    [Then(@"^the booking is ""not paid"" with (\d+\.\d\d) from the wallet and (\d+\.\d\d) open$")]
    public async Task NotPaidWithOpen(string wallet, string open)
    {
        var payment = await PaymentAsync();
        Assert.Equal((PaymentStatus.NotPaid, Amount(wallet), Amount(open)), (payment.Status, payment.Wallet, payment.Open));
    }

    // --- Refunds ---

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) paid from the wallet$")]
    public Task PaidBookingEmptyWallet(string userName, string total) => PaidBooking(userName, total, null);

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) paid from the wallet and the wallet has balance (\d+\.\d\d)$")]
    public async Task PaidBooking(string userName, string total, string? balance)
    {
        var after = string.IsNullOrEmpty(balance) ? 0m : Amount(balance);
        await SetBalanceAsync(userName, Amount(total) + after);
        await BookedAsync(userName, Amount(total), true);
        Assert.Equal(after, await BalanceAsync(userName));
    }

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) with (\d+\.\d\d) paid from the wallet and (\d+\.\d\d) marked paid$")]
    public async Task PartlyFromWallet(string userName, string total, string wallet, string manual)
    {
        await SetBalanceAsync(userName, Amount(wallet));
        await BookedAsync(userName, Amount(total), true);
        await MarkPaidAsync();
        var payment = await PaymentAsync();
        Assert.Equal((PaymentStatus.Paid, Amount(wallet), Amount(manual)), (payment.Status, payment.Wallet, payment.Manual));
        _before = await BalanceAsync(userName);
    }

    [When(@"^the booking is cancelled$")]
    public async Task BookingCancelled()
    {
        _before = await BalanceAsync("jdoe");
        await CancelBookingAsync();
    }

    [Then(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d) and the booking shows ""refunded to wallet""$")]
    public async Task RefundedBalance(string userName, string balance)
    {
        Assert.Equal(Amount(balance), await BalanceAsync(userName));
        Assert.True((await PaymentAsync()).Refunded > 0m);
    }

    [Then(@"^the wallet of ""(\w+)"" gets a refund of (\d+\.\d\d)$")]
    public async Task GetsRefund(string userName, string amount)
    {
        Assert.Equal(_before + Amount(amount), await BalanceAsync(userName));
        var refund = Assert.Single((await WalletAsync(userName)).Transactions, t => t.Kind == WalletTransactionKind.Refund);
        Assert.Equal((Amount(amount), _booking), (refund.Amount, refund.BookingId));
    }

    [Given(@"^""(\w+)"" registered for a workshop with fee (\d+\.\d\d) paid from the wallet$")]
    public async Task RegisteredFromWallet(string userName, string fee)
    {
        await SetBalanceAsync(userName, Amount(fee));
        await WorkshopAsync(Amount(fee));
        await EnterAsync(userName, waitingList: false);
        Assert.Equal(0m, await BalanceAsync(userName));
    }

    [When(@"^the workshop is cancelled$")]
    public Task WorkshopCancelled() => driver.CancelEventAsync(_event!.Value, "Ill");

    [Then(@"^the wallet of ""(\w+)"" has a transaction ""refund"" of (\d+\.\d\d) linked to the registration$")]
    public async Task RefundLinkedToRegistration(string userName, string amount)
    {
        var registration = await RegistrationAsync(userName);
        await using var db = await driver.DbAsync();
        var refund = await db.WalletTransactions.AsNoTracking().SingleAsync(t => t.UserId == registration.UserId && t.Kind == WalletTransactionKind.Refund);
        Assert.Equal((Amount(amount), registration.Id), (refund.Amount, refund.EventRegistrationId));
    }

    [Given(@"^""(\w+)"" waits for a workshop with fee (\d+\.\d\d) paid from the wallet$")]
    public async Task WaitsFromWallet(string userName, string fee)
    {
        await SetBalanceAsync(userName, Amount(fee));
        await WorkshopAsync(Amount(fee), places: 1);
        await EnterAsync("user1", waitingList: false, useWallet: false);
        await EnterAsync(userName, waitingList: true);
        Assert.Equal(0m, await BalanceAsync(userName));
        _before = 0m;
    }

    [When(@"^the workshop starts and ""(\w+)"" got no place$")]
    public async Task WorkshopStarts(string userName)
    {
        driver.Server.SetLocal(driver.Day(1, 13));
        await driver.WithAsync<EventRegistrationService, int>(s => s.ProcessAsync());
        Assert.Equal(EventRegistrationStatus.WaitingEnded, (await RegistrationAsync(userName)).Status);
    }

    [Then(@"^the fee is refunded to the wallet of ""(\w+)""$")]
    public async Task FeeRefunded(string userName)
    {
        var registration = await RegistrationAsync(userName);
        var refund = Assert.Single((await WalletAsync(userName)).Transactions, t => t.Kind == WalletTransactionKind.Refund);
        Assert.Equal(refund.Amount, await BalanceAsync(userName));
        await using var db = await driver.DbAsync();
        Assert.Equal(registration.Id, (await db.WalletTransactions.SingleAsync(t => t.Id == refund.Id)).EventRegistrationId);
    }

    [When(@"^""(\w+)"" (extends|shortens) the booking so that its total is (\d+\.\d\d)$")]
    public async Task ChangesTotal(string actor, string _, string total)
    {
        _before = await BalanceAsync("jdoe");
        await ChangeTotalAsync(actor, Amount(total));
    }

    [Then(@"^the wallet of ""(\w+)"" gets a refund of (\d+\.\d\d) and the booking stays ""paid""$")]
    public async Task RefundAndPaid(string userName, string amount)
    {
        await GetsRefund(userName, amount);
        Assert.Equal(PaymentStatus.Paid, (await PaymentAsync()).Status);
    }

    [Given(@"^""(\w+)"" had a booking with total (\d+\.\d\d) marked ""paid"" that is cancelled$")]
    public async Task CancelledPaidBooking(string userName, string total)
    {
        await BookedAsync(userName, Amount(total), false);
        await MarkPaidAsync();
        await CancelBookingAsync();
        _before = await BalanceAsync(userName);
    }

    [Given(@"^""(\w+)"" has a paid booking that is not cancelled$")]
    public async Task PaidNotCancelled(string userName)
    {
        await BookedAsync(userName, PerHour, false);
        await MarkPaidAsync();
    }

    [When(@"^""(\w+)"" (?:tries to refund|refunds) it to the wallet$")]
    public async Task Refunds(string actor)
    {
        await UserAsync(actor);
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s => s.RefundToWalletAsync(driver.Principal(actor), _booking!.Value));
    }

    [Then(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d) more and the booking shows ""refunded to wallet""$")]
    public async Task BalanceMore(string userName, string amount)
    {
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => p.Code)));
        Assert.Equal(_before + Amount(amount), await BalanceAsync(userName));
        Assert.Equal(Amount(amount), (await PaymentAsync()).Refunded);
    }

    [Then(@"^the refund is rejected$")]
    public void RefundRejected()
    {
        Assert.False(_bookingResult!.Succeeded, "The refund was saved.");
        Assert.Contains(_bookingResult.Problems, p => p.Code == BookingProblemCode.NotCancelled);
    }

    // --- Viewing and deleting ---

    [When(@"^""(\w+)"" opens the wallet of ""(\w+)""$")]
    public async Task Opens(string viewer, string userName)
    {
        var userId = await UserAsync(userName);
        _viewed = await driver.WithAsync<WalletService, WalletView?>(s => s.GetAsync(driver.Principal(viewer), userId));
    }

    [Given(@"^""(\w+)"" holds ""Manage wallets"" and the wallet of ""(\w+)"" has balance (\d+\.\d\d)$")]
    public async Task StaffAndBalance(string staff, string userName, string balance)
    {
        await UserAsync(staff);
        await SetBalanceAsync(userName, Amount(balance));
    }

    [Then(@"^the wallet shows balance (\d+\.\d\d)$")]
    public void ShowsBalance(string balance)
    {
        Assert.NotNull(_viewed);
        Assert.Equal(Amount(balance), _viewed.Balance);
    }

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) marked ""paid""$")]
    public async Task MarkedPaid(string userName, string total)
    {
        await BookedAsync(userName, Amount(total), false);
        await MarkPaidAsync();
    }

    [When(@"^""(\w+)"" changes the booking to a budget$")]
    public async Task ChangesToBudget(string actor)
    {
        const string userName = "jdoe";
        _before = await BalanceAsync(userName);
        await UserAsync(actor);
        var userId = await UserAsync(userName);
        var admin = await driver.AdministratorAsync();
        var input = new BudgetInput("Drone prototype", null, userId, [userId], 500m, new DateOnly(2030, 1, 1), new DateOnly(2030, 12, 31), false,
            BudgetPurposeMode.None);
        var budget = await driver.WithAsync<BudgetService, BudgetResult>(s => s.CreateAsync(admin, input));
        Assert.True(budget.Succeeded, string.Join(", ", budget.Problems.Select(p => p.Code)));
        var details = (await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(admin, _booking!.Value)))!;
        var request = new BookingRequest(userId, details.Booking.Start, details.Booking.End, driver.Resource(Laser), [], null, BudgetId: budget.Id);
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.ChangeAsync(driver.Principal(actor), _booking!.Value, details.Booking.ChangedAt, request));
        Assert.True(_bookingResult.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => p.Code)));
        Assert.Equal("Drone prototype", (await PaymentAsync()).Budget);
    }

    [When(@"^an administrator deletes ""(\w+)""$")]
    public async Task AdminDeletes(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the wallet of ""(\w+)"" and its transactions no longer exist$")]
    public async Task WalletGone(string userName)
    {
        var userId = driver.User(userName).Id;
        await using var db = await driver.DbAsync();
        Assert.False(await db.WalletTransactions.AnyAsync(t => t.UserId == userId));
        Assert.Null(await driver.WithAsync<WalletService, WalletView?>(async s => await s.GetAsync(await driver.AdministratorAsync(), userId)));
    }
}
