using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Budgets;
using Slotter.Data;
using Slotter.Email;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Wallets;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Awaiting payment, confirmation, deadline and expiry through <see cref="BookingService"/>, <see cref="EventRegistrationService"/> and
/// <see cref="WalletService"/>. Today is Monday 2030-01-14 09:00. "Laser cutter" costs 12.00 per hour, so a total of 12.00 is one hour.
/// "office" holds "Manage wallets" and credits wallets; "assistant" holds "Book for others". "When it is …" runs the expiry of the
/// minute job.
/// </summary>
[Binding]
[Scope(Feature = "payment-confirmation")]
public sealed class PaymentConfirmationSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Laser = "Laser cutter";
    private const decimal PerHour = 12m;

    private BookingResult? _result;
    private int? _booking;
    private int? _event;
    private int? _budget;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            string[] permissions = userName switch
            {
                "office" => [Permissions.ManageWallets],
                "assistant" => [Permissions.BookForOthers, Permissions.ViewBookings],
                _ => [Permissions.BookResources],
            };
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private static decimal Amount(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private static TimeSpan Time(string value) => TimeSpan.Parse(value, CultureInfo.InvariantCulture);

    private static int Offset(string day) => day switch
    {
        "Monday" => 0,
        "Tuesday" => 1,
        "Friday" => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(day), day, null),
    };

    private DateTime At(string day, string time) => driver.Day(Offset(day), 0) + Time(time);

    private async Task EnsureLaserAsync(int instances = 1)
    {
        if (!driver.ResourceNames.Contains(Laser))
        {
            await driver.CreateResourceAsync(Laser, configure: r =>
            {
                r.Price = PerHour;
                r.PriceUnit = Slotter.Bookables.PriceUnit.Hour;
                r.Instances = instances;
            });
        }
    }

    private async Task CreditAsync(string userName, decimal amount)
    {
        var userId = await UserAsync(userName);
        await UserAsync("office");
        var result = await driver.WithAsync<WalletService, WalletResult>(s => s.CreditAsync(driver.Principal("office"), userId, amount, "Cash top-up"));
        Assert.True(result.Succeeded, result.Problem?.ToString());
    }

    private async Task<BookingResult> BookAsync(string userName, DateTime start, decimal total, bool useWallet = false, string resource = Laser,
        int? budget = null)
    {
        await UserAsync(userName);
        await EnsureLaserAsync();
        var hours = total > 0 ? (double)(total / PerHour) : 1;
        var request = new BookingRequest(driver.User(userName).Id, start, start.AddHours(hours), driver.Resource(resource), [], null,
            BudgetId: budget, BudgetPurpose: budget is null ? null : "Prototype", UseWallet: useWallet);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
        if (_result.Succeeded)
        {
            _booking = _result.Id;
        }

        return _result;
    }

    private async Task BookedAsync(string userName, DateTime start, decimal total, bool useWallet = false)
    {
        var result = await BookAsync(userName, start, total, useWallet);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task<Booking> BookingAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == _booking);
    }

    private async Task<BookingPayment> PaymentAsync()
    {
        var admin = await driver.AdministratorAsync();
        return (await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(admin, _booking!.Value)))!.Payment!;
    }

    private async Task<EventRegistration> RegistrationAsync(string userName)
    {
        var id = driver.User(userName).Id;
        await using var db = await driver.DbAsync();
        return await db.EventRegistrations.AsNoTracking().SingleAsync(r => r.EventId == _event && r.UserId == id);
    }

    /// <summary>"jdoe" registers for <paramref name="name"/> on Wednesday 13:00–15:00 with fee 20.00, without the wallet.</summary>
    private async Task RegisteredAsync(string userName, string name)
    {
        await UserAsync(userName);
        _event = await driver.CreateEventAsync(new EventInput(name, null, driver.Day(2, 13), driver.Day(2, 15), null, 20m,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true)));
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(driver.Principal(userName), _event!.Value, new Dictionary<string, string?>(), true));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        Assert.True((await RegistrationAsync(userName)).IsAwaitingPayment);
    }

    private async Task MarkPaidAsync(string userName, string? details = null)
    {
        await UserAsync(userName);
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(driver.Principal(userName), _booking!.Value, true, details: details));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private T Service<T>() where T : notnull => Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<T>(driver.Server.Services);

    private IEnumerable<EmailMessage> MailsTo(string userName) => driver.Server.Emails.Sent.Where(m => m.To.Address == $"{userName}@example.org");

    // --- Awaiting payment and confirmed ---

    [Given(@"^""(\w+)"" booked ""Laser cutter"" with total (\d+\.\d\d) and the booking is awaiting payment$")]
    public async Task BookedAwaiting(string userName, string total)
    {
        await BookedAsync(userName, driver.Day(1, 13), Amount(total));
        Assert.True((await BookingAsync()).IsAwaitingPayment);
    }

    [When(@"^""(\w+)"" holds ""Book for others"" and marks it as paid with the payment details ""([^""]+)""$")]
    public Task MarksPaidWithDetails(string userName, string details) => MarkPaidAsync(userName, details);

    [Then(@"^the booking is confirmed$")]
    public async Task Confirmed()
    {
        Assert.True(_result?.Succeeded ?? true, string.Join(", ", _result?.Problems.Select(p => p.Code) ?? []));
        var booking = await BookingAsync();
        Assert.NotNull(booking.ConfirmedAt);
        Assert.False(booking.IsAwaitingPayment);
    }

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" and ""Laser cutter"" costs (\d+\.\d\d) for the chosen time$")]
    public async Task BudgetMember(string userName, string budget, string total)
    {
        Assert.Equal(PerHour, Amount(total));
        var member = await UserAsync(userName);
        await EnsureLaserAsync();
        var input = new BudgetInput(budget, null, await driver.AdminIdAsync(), [member], 500m, new DateOnly(2030, 1, 1), new DateOnly(2030, 12, 31),
            false, BudgetPurposeMode.Optional);
        var result = await driver.WithAsync<BudgetService, BudgetResult>(async s => await s.CreateAsync(await driver.AdministratorAsync(), input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        _budget = result.Id;
    }

    [When(@"^""(\w+)"" books it on ""([^""]+)""$")]
    public Task BooksOnBudget(string userName, string _) => BookAsync(userName, driver.Day(1, 13), PerHour, budget: _budget);

    [Given(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d) and ""Laser cutter"" costs (\d+\.\d\d) for the chosen time$")]
    public async Task WalletAndPrice(string userName, string balance, string total)
    {
        Assert.Equal(PerHour, Amount(total));
        await CreditAsync(userName, Amount(balance));
    }

    [When(@"^""(\w+)"" books it with ""Use wallet balance""$")]
    public Task BooksWithWallet(string userName) => BookAsync(userName, driver.Day(1, 13), PerHour, useWallet: true);

    [Then(@"^the booking is awaiting payment with (\d+\.\d\d) open$")]
    public async Task AwaitingWithOpen(string open)
    {
        Assert.True((await BookingAsync()).IsAwaitingPayment);
        Assert.Equal(Amount(open), (await PaymentAsync()).Open);
    }

    [When(@"^""(\w+)"" books ""Soldering station"" with total 0\.00$")]
    public async Task BooksFree(string userName)
    {
        await driver.CreateResourceAsync("Soldering station", configure: r => r.Price = 0m);
        await BookAsync(userName, driver.Day(1, 13), 0m, resource: "Soldering station");
    }

    // --- Confirmed stays confirmed ---

    [Given(@"^""(\w+)"" has a confirmed booking with total (\d+\.\d\d) paid from the wallet$")]
    public async Task ConfirmedFromWallet(string userName, string total)
    {
        await CreditAsync(userName, Amount(total));
        await BookedAsync(userName, driver.Day(1, 13), Amount(total), useWallet: true);
        Assert.NotNull((await BookingAsync()).ConfirmedAt);
    }

    [When(@"^""(\w+)"" extends it so that the total is (\d+\.\d\d)$")]
    public async Task Extends(string actor, string total)
    {
        await UserAsync(actor);
        var booking = await BookingAsync();
        var request = new BookingRequest(booking.UserId!, booking.Start, booking.Start.AddHours((double)(Amount(total) / PerHour)), booking.ResourceId, [],
            null, UseWallet: true);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(actor), _booking!.Value, booking.ChangedAt, request));
        Assert.True(_result.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));
    }

    [Then(@"^the booking is confirmed with (\d+\.\d\d) open$")]
    public async Task ConfirmedWithOpen(string open)
    {
        await Confirmed();
        Assert.Equal(Amount(open), (await PaymentAsync()).Open);
    }

    // --- Awaiting payment holds the place ---

    [Given(@"^""Laser cutter"" with 1 instance is booked by ""(\w+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and the booking is awaiting payment$")]
    public async Task HeldWhileAwaiting(string userName, string from, string _)
    {
        await EnsureLaserAsync(instances: 1);
        await BookedAsync(userName, At("Monday", from), PerHour);
        Assert.True((await BookingAsync()).IsAwaitingPayment);
    }

    [When(@"^""(\w+)"" books it Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task SecondUser(string userName, string from, string _) => BookAsync(userName, At("Monday", from), PerHour);

    [Then(@"^the booking is rejected with ""([^""]+)""$")]
    public void Rejected(string message)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The booking was saved.");
        Assert.Contains(_result.Problems, p => service.Matches(p, message));
    }

    // --- Payment deadline ---

    [Given(@"^`Payments:Deadline` is not configured and it is Monday (\d\d:\d\d)$")]
    [Given(@"^it is Monday (\d\d:\d\d)$")]
    public void ItIsMonday(string time) => driver.Server.SetLocal(At("Monday", time));

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d) for (Monday|Friday) (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BooksFor(string userName, string total, string day, string from, string _) =>
        BookedAsync(userName, At(day, from), Amount(total));

    [Then(@"^the booking is awaiting payment until (Monday|Tuesday) (\d\d:\d\d)$")]
    public async Task AwaitingUntil(string day, string time)
    {
        var booking = await BookingAsync();
        Assert.True(booking.IsAwaitingPayment);
        Assert.Equal(TimeZoneInfo.ConvertTimeToUtc(At(day, time), TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone)), booking.PaymentDueAt);
    }

    // --- Expiry ---

    [Given(@"^""(\w+)"" has a booking of ""Laser cutter"" awaiting payment until Tuesday 10:00$")]
    public async Task AwaitingUntilTuesday(string userName)
    {
        ItIsMonday("10:00");
        await BookedAsync(userName, At("Friday", "13:00"), PerHour);
    }

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d), (\d+\.\d\d) from the wallet, awaiting payment until Tuesday 10:00$")]
    public async Task PartlyFromWalletUntilTuesday(string userName, string total, string wallet)
    {
        ItIsMonday("10:00");
        await CreditAsync(userName, Amount(wallet));
        await BookedAsync(userName, At("Friday", "13:00"), Amount(total), useWallet: true);
        Assert.Equal(0m, await driver.WithAsync<WalletService, decimal>(s => s.BalanceAsync(driver.User(userName).Id)));
    }

    [When(@"^it is Tuesday (\d\d:\d\d)$")]
    public async Task ItIsTuesday(string time)
    {
        driver.Server.Emails.Sent.Clear();
        driver.Server.SetLocal(At("Tuesday", time));
        await driver.WithAsync<BookingService, int>(s => s.ExpireUnpaidAsync());
        await driver.WithAsync<EventRegistrationService, int>(s => s.ExpireUnpaidAsync());
    }

    [Then(@"^the booking shows ""cancelled"" with ""not paid in time"" and ""Laser cutter"" is free again$")]
    public async Task ExpiredAndFree()
    {
        var booking = await BookingAsync();
        Assert.True(booking.IsCancelled);
        Assert.True(booking.ExpiredUnpaid);
        var summary = (await driver.WithAsync<BookingService, List<BookingSummary>>(s => s.GetMineAsync(driver.Principal("jdoe"), true)))
            .Single(b => b.Id == _booking);
        Assert.Equal("cancelled, not paid in time", ServiceSteps.InEnglish(() => Slotter.Components.Pages.Bookings.PaymentText.Summary(summary, "EUR",
            Service<Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings>>(), Service<LocalClock>())));
        var expired = _booking;
        Assert.True((await BookAsync("anna", booking.Start, PerHour)).Succeeded, "The instance is still held.");
        _booking = expired;
    }

    [Then(@"^the wallet of ""(\w+)"" shows a refund of (\d+\.\d\d)$")]
    public async Task Refund(string userName, string amount)
    {
        var admin = await driver.AdministratorAsync();
        var userId = driver.User(userName).Id;
        var wallet = (await driver.WithAsync<WalletService, WalletView?>(s => s.GetAsync(admin, userId)))!;
        var refund = Assert.Single(wallet.Transactions, t => t.Kind == WalletTransactionKind.Refund);
        Assert.Equal((Amount(amount), _booking), (refund.Amount, refund.BookingId));
        Assert.Equal(Amount(amount), wallet.Balance);
    }

    // --- Payment emails ---

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d) awaiting payment until Tuesday 10:00$")]
    public async Task BooksAwaitingUntilTuesday(string userName, string total)
    {
        ItIsMonday("10:00");
        await BookedAsync(userName, At("Friday", "13:00"), Amount(total));
    }

    [Then(@"^the email to ""(\w+)"" states ""awaiting payment"", (\d+\.\d\d) and Tuesday 10:00$")]
    public void EmailStatesDeadline(string userName, string amount)
    {
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.BookingConfirmation);
        var deadline = ServiceSteps.InEnglish(() => BookingFormat.DayTime(At("Tuesday", "10:00")));
        Assert.Contains($"Awaiting payment until {deadline}, €{amount} open", mail.TextBody);
    }

    [Given(@"^""(\w+)"" has a booking awaiting payment$")]
    public async Task HasAwaitingBooking(string userName)
    {
        await BookedAsync(userName, driver.Day(1, 13), PerHour);
        driver.Server.Emails.Sent.Clear();
    }

    [When(@"^""(\w+)"" marks it as paid$")]
    public Task MarksPaid(string userName) => MarkPaidAsync(userName);

    [Then(@"^""(\w+)"" receives an email that the booking is confirmed$")]
    public void BookingConfirmedMail(string userName) =>
        Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.BookingConfirmed);

    [Given(@"^""(\w+)"" has a registration awaiting payment until Tuesday 10:00$")]
    public async Task RegistrationUntilTuesday(string userName)
    {
        ItIsMonday("10:00");
        await RegisteredAsync(userName, "Workshop");
    }

    [Then(@"^""(\w+)"" receives an email that the registration was cancelled because it was not paid in time$")]
    public async Task RegistrationExpiredMail(string userName)
    {
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.EventRegistrationPaymentExpired);
        Assert.Contains("not paid in time", mail.TextBody);
        Assert.Equal(EventRegistrationStatus.Cancelled, (await RegistrationAsync(userName)).Status);
    }

    // --- Payment confirmation events ---

    [Given(@"^""(\w+)"" has a registration for ""([^""]+)"" awaiting payment$")]
    public Task RegistrationAwaiting(string userName, string name) => RegisteredAsync(userName, name);

    [When(@"^""(\w+)"" pays the fee from the wallet$")]
    public async Task PaysFeeFromWallet(string userName)
    {
        await CreditAsync(userName, 20m);
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.PayFromWalletAsync(driver.Principal(userName), _event!.Value));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^the event log shows ""registration confirmed"" for ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogsConfirmation(string userName, string name) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("paid and confirmed") && e.Contains(userName) && e.Contains(name));
}
