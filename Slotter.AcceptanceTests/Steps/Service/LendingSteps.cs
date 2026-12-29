using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.OpeningHours;
using Slotter.Payments;
using Slotter.Resources;
using Slotter.Wallets;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Loans through <see cref="BookingService"/>. Today is Monday 2030-01-14 09:00; weekdays mean this week, an end after a later start the
/// next such day. "Camera" is lendable, 10.00 per day, slot length 1 hour, open every day all day, end may lie outside opening hours.
/// "desk" holds "Complete bookings", "Book for others" and "View bookings". A loan of "jdoe" that a step does not date runs Monday 10:00 to
/// Wednesday 10:00. A user who extends without naming a payment pays from the wallet, which the step tops up.
/// </summary>
[Binding]
[Scope(Feature = "lending")]
public sealed class LendingSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Camera = "Camera";

    private int? _loan;
    private BookingResult? _result;
    private BookingDetails? _details;
    private decimal _totalBefore;
    private DateTime _endBefore;
    private ResourceResult? _save;

    // --- Helpers ---

    private async Task UserAsync(string userName)
    {
        if (driver.HasUser(userName))
        {
            return;
        }

        string[] permissions = userName switch
        {
            "desk" => [Permissions.CompleteBookings, Permissions.BookForOthers, Permissions.ViewBookings],
            "office" => [Permissions.ManageWallets],
            _ => [Permissions.BookResources],
        };
        await driver.CreateUserAsync(userName, permissions, act: false);
    }

    private async Task<int> AlwaysOpenAsync()
    {
        try
        {
            return driver.Schedule("Always");
        }
        catch (InvalidOperationException)
        {
            var schedule = new OpeningHoursSchedule { Name = "Always" };
            foreach (var day in Enum.GetValues<DayOfWeek>())
            {
                schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 0, EndMinute = TimeWindow.MinutesPerDay });
            }

            return await driver.CreateScheduleAsync(schedule);
        }
    }

    private async Task CameraAsync(Action<Resource>? configure = null)
    {
        var schedule = await AlwaysOpenAsync();
        await driver.CreateResourceAsync(Camera, configure: r =>
        {
            (r.Price, r.PriceUnit, r.SlotMinutes, r.EndRule, r.DefaultScheduleId, r.Lendable) = (10m, PriceUnit.Day, 60, EndRule.EndMayExceed, schedule, true);
            configure?.Invoke(r);
        });
    }

    /// <summary>The time a spec names as "Friday 10:00", the first such day not before <paramref name="after"/>'s day (today by default).</summary>
    private DateTime At(string day, string time, DateTime? after = null)
    {
        var offset = ServiceSteps.Offset(day);
        var at = service.At(time, offset);
        while (after is { } a && at <= a)
        {
            at = at.AddDays(7);
        }

        return at;
    }

    private async Task<BookingResult> BookAsync(string userName, DateTime start, DateTime end, IReadOnlyList<string>? devices = null,
        bool useWallet = false, string resource = Camera, int? budgetId = null)
    {
        await UserAsync(userName);
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(resource), [], Devices: devices, UseWallet: useWallet,
            BudgetId: budgetId);
        BookingResult? result = null;
        var now = driver.Day(0, 9);
        await driver.Server.AtAsync(start < now ? start.AddDays(-1) : now, async () =>
            result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request)));
        _result = result;
        if (result!.Succeeded)
        {
            _loan = result.Id;
        }

        return result;
    }

    private async Task<int> LoanAsync(string userName, DateTime start, DateTime end, bool useWallet = false)
    {
        await CameraAsync();
        var result = await BookAsync(userName, start, end, useWallet: useWallet);
        Assert.True(result.Succeeded, string.Join(", ", service.Texts(result.Problems)));
        return result.Id!.Value;
    }

    /// <summary>Hands the loan over as "desk" at its start.</summary>
    private async Task HandOverAsync(int id, DateTime start, IReadOnlyDictionary<string, string?>? values = null)
    {
        await UserAsync("desk");
        BookingResult? result = null;
        await driver.Server.AtAsync(start, async () =>
            result = await driver.WithAsync<BookingService, BookingResult>(s => s.HandOverAsync(driver.Principal("desk"), id, values)));
        Assert.True(result!.Succeeded, string.Join(", ", service.Texts(result.Problems)));
    }

    private async Task<int> LentAsync(string userName, DateTime start, DateTime end)
    {
        var id = await LoanAsync(userName, start, end);
        await HandOverAsync(id, start);
        return id;
    }

    private async Task<BookingDetails> DetailsAsync(string? userName = null) =>
        await driver.WithAsync<BookingService, BookingDetails?>(async s =>
            await s.GetAsync(userName is null ? await driver.AdministratorAsync() : driver.Principal(userName), _loan!.Value))
        ?? throw new InvalidOperationException($"Loan {_loan} not found.");

    private static LoanState State(string text) => text switch
    {
        "reserved" => LoanState.Reserved,
        "not picked up" => LoanState.NotPickedUp,
        "lent" => LoanState.Lent,
        "overdue" => LoanState.Overdue,
        "returned" => LoanState.Returned,
        "cancelled" => LoanState.Cancelled,
        _ => throw new ArgumentException($"Unknown loan state \"{text}\"."),
    };

    private void ExpectSucceeded() => Assert.True(_result!.Succeeded, string.Join(", ", service.Texts(_result.Problems)));

    private void ExpectRejected(string message)
    {
        Assert.False(_result!.Succeeded, "The action succeeded.");
        service.AssertReported(_result.Problems, message);
    }

    private async Task CreditAsync(string userName, decimal amount)
    {
        await UserAsync(userName);
        await UserAsync("office");
        var userId = driver.User(userName).Id;
        var result = await driver.WithAsync<WalletService, WalletResult>(s => s.CreditAsync(driver.Principal("office"), userId, amount, "Top-up"));
        Assert.True(result.Succeeded, result.Problem?.ToString());
    }

    private async Task ExtendAsync(string userName, DateTime newEnd, ExtensionPayment payment, decimal? added = null)
    {
        await UserAsync(userName);
        var before = await DetailsAsync();
        (_totalBefore, _endBefore) = (before.Booking.Total, before.Booking.End);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.ExtendAsync(driver.Principal(userName), _loan!.Value, newEnd, payment, added));
    }

    private static BookingField HandOverField(string label, bool required) => new()
    {
        Name = label, Label = label, Type = BookingAttributeType.Checkbox, Required = required, Phase = BookingFieldPhase.HandOver,
        FilledBy = BookingFieldFilledBy.Staff,
    };

    private async Task<string> FieldKeyAsync(string label)
    {
        var resource = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(Camera))))!;
        return BookingFieldRules.KeyPrefix + resource.FieldAssignments.Single(a => a.Field!.Label == label).FieldId;
    }

    // --- Lendable resources ---

    [Given(@"^""Camera"" is lendable$")]
    public Task IsLendable() => CameraAsync();

    [When(@"^""(\w+)"" books ""Camera"" Monday (\d\d:\d\d) to Wednesday (\d\d:\d\d)$")]
    public async Task Books(string userName, string start, string end) =>
        await BookAsync(userName, At("Monday", start), At("Wednesday", end));

    [Then(@"^the booking is a loan in the state ""([^""]+)""$")]
    public async Task IsLoanInState(string state)
    {
        ExpectSucceeded();
        var details = await DetailsAsync();
        Assert.True(details.Booking.IsLoan);
        Assert.Equal(State(state), details.Loan!.State);
    }

    [When(@"^an event using ""Camera"" Monday (\d\d:\d\d)–(\d\d:\d\d) is saved$")]
    public async Task EventSaved(string start, string end) =>
        await driver.CreateEventAsync(new Slotter.Events.EventInput("Photo walk", null, At("Monday", start), At("Monday", end), null, null,
            await driver.AdminIdAsync(), [new Slotter.Events.EventResourceInput(driver.Resource(Camera), Slotter.Events.EventResourceMode.Use, null)]));

    [Then(@"^the event's booking is not a loan$")]
    public async Task EventBookingNotALoan()
    {
        await using var db = await driver.DbAsync();
        var booking = await db.Bookings.SingleAsync(b => b.EventId != null);
        Assert.False(booking.IsLoan);
    }

    // --- Loan states ---

    [Given(@"^""(\w+)"" has a lent loan of ""Camera"" that ended an hour ago$")]
    public async Task LentEnded(string userName) =>
        await LentAsync(userName, driver.Day(-1, 8), driver.Day(0, 8));

    [Given(@"^""(\w+)"" has a lent loan of ""Camera""$")]
    public async Task Lent(string userName) => await LentAsync(userName, At("Monday", "10:00"), At("Wednesday", "10:00"));

    [When(@"^""(\w+)"" opens its details page$")]
    public async Task OpensDetails(string userName)
    {
        await UserAsync(userName);
        _details = await DetailsAsync(userName);
    }

    [Then(@"^the loan shows ""(overdue|not picked up)""$")]
    public void ShowsState(string state) => Assert.Equal(State(state), _details!.Loan!.State);

    [When(@"^""(\w+)"" tries to cancel it$")]
    public async Task TriesToCancel(string userName)
    {
        await UserAsync(userName);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.CancelAsync(driver.Principal(userName), _loan!.Value));
    }

    [Then(@"^the cancellation is rejected with ""([^""]+)""$")]
    public void CancelRejected(string message) => ExpectRejected(message);

    [When(@"^""(\w+)"" tries to change its end$")]
    public async Task TriesToChangeEnd(string userName)
    {
        await UserAsync(userName);
        var booking = (await DetailsAsync()).Booking;
        var request = new BookingRequest(booking.UserId!, booking.Start, booking.End.AddHours(1), booking.ResourceId!.Value, []);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(userName), _loan!.Value, booking.ChangedAt, request));
    }

    [Then(@"^the change is rejected with ""([^""]+)""$")]
    public void ChangeRejected(string message) => ExpectRejected(message);

    // --- Hand-over ---

    [Given(@"^""Camera"" has the hand-over field ""([^""]+)"" \(checkbox, required\) and ""(\w+)"" has a reserved loan starting today$")]
    public async Task HandOverFieldAndLoan(string label, string userName)
    {
        await CameraAsync(r => r.FieldAssignments = [BookingFieldAssignment.New(HandOverField(label, required: true))]);
        await LoanAsync(userName, At("Monday", "10:00"), At("Wednesday", "10:00"));
    }

    [When(@"^""(\w+)"" hands it over with ""([^""]+)"" checked$")]
    public async Task HandsOverChecked(string userName, string label)
    {
        await UserAsync(userName);
        var values = new Dictionary<string, string?> { [await FieldKeyAsync(label)] = "true" };
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.HandOverAsync(driver.Principal(userName), _loan!.Value, values));
    }

    [Then(@"^the loan is ""lent"" and shows ""([^""]+)"" with ""(\w+)""$")]
    public async Task LentAndShows(string line, string userName)
    {
        ExpectSucceeded();
        var details = await DetailsAsync();
        Assert.Equal(LoanState.Lent, details.Loan!.State);
        Assert.Equal(userName, details.Loan.HandedOverBy!.UserName);
        var localizer = driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        var rows = ServiceSteps.InEnglish(() => string.Join("\n", details.Completion.Rows(details.Booking, BookingFieldPhase.HandOver, localizer, "deleted user")
            .Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}"))).Split('\n');
        Assert.Contains(rows, r => string.Equals(r, line, StringComparison.OrdinalIgnoreCase));
    }

    [Given(@"^""(\w+)"" has a reserved loan of ""Camera"" starting (today|tomorrow)$")]
    public async Task ReservedLoan(string userName, string day)
    {
        var start = driver.Day(day == "today" ? 0 : 1, 10);
        await LoanAsync(userName, start, At("Wednesday", "10:00"));
    }

    [When(@"^""(\w+)"" tries to hand it over$")]
    public async Task TriesToHandOver(string userName)
    {
        await UserAsync(userName);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.HandOverAsync(driver.Principal(userName), _loan!.Value, null));
    }

    [Then(@"^the hand-over is rejected with ""([^""]+)""$")]
    public void HandOverRejected(string message) => ExpectRejected(message);

    [Given(@"^""(\w+)"" had a reserved loan of ""Camera"" that ended yesterday$")]
    public async Task EndedYesterday(string userName) => await LoanAsync(userName, driver.Day(-2, 10), driver.Day(-1, 10));

    [Then(@"^the loan shows ""not picked up"" and offers no hand-over$")]
    public void NotPickedUp()
    {
        Assert.Equal(LoanState.NotPickedUp, _details!.Loan!.State);
        Assert.False(_details.Loan.CanHandOver);
    }

    // --- Devices ---

    [When(@"^""(\w+)"" books ""Camera"" with the devices ""([^""]+)"" and ""([^""]+)""$")]
    public async Task BooksWithDevices(string userName, string first, string second) =>
        await BookAsync(userName, At("Monday", "10:00"), At("Wednesday", "10:00"), [first, second]);

    [Then(@"^the loan shows the devices ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ShowsDevices(string first, string second)
    {
        ExpectSucceeded();
        Assert.Equal([first, second], (await DetailsAsync()).Booking.Devices);
    }

    [When(@"^""(\w+)"" books a lendable resource with (\d+) devices$")]
    public async Task BooksWithManyDevices(string userName, int count)
    {
        await CameraAsync();
        await BookAsync(userName, At("Monday", "10:00"), At("Wednesday", "10:00"), Enumerable.Range(1, count).Select(i => $"Device {i}").ToList());
    }

    [Then(@"^the booking is rejected with a message at the devices$")]
    public void RejectedAtDevices()
    {
        Assert.False(_result!.Succeeded, "The booking was saved.");
        Assert.Contains(_result.Problems, p => p.Field == BookingFields.Devices);
    }

    // --- Returning ---

    [Given(@"^""Camera"" with 1 instance is lent to ""(\w+)"" until Friday (\d\d:\d\d) and it is Wednesday (\d\d:\d\d)$")]
    public async Task LentUntilFriday(string userName, string end, string now)
    {
        await LentAsync(userName, At("Monday", "10:00"), At("Friday", end));
        driver.Server.SetLocal(At("Wednesday", now));
    }

    [When(@"^""(\w+)"" completes the loan$")]
    public async Task Completes(string userName)
    {
        await UserAsync(userName);
        _totalBefore = (await DetailsAsync()).Booking.Total;
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.CompleteAsync(driver.Principal(userName), _loan!.Value, null));
    }

    [Then(@"^the loan is ""returned"" with its price unchanged and ""(\w+)"" can book ""Camera"" Thursday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task ReturnedAndFree(string userName, string start, string end)
    {
        ExpectSucceeded();
        var details = await DetailsAsync();
        Assert.Equal(LoanState.Returned, details.Loan!.State);
        Assert.Equal(_totalBefore, details.Booking.Total);
        var booked = await BookAsync(userName, At("Thursday", start), At("Thursday", end));
        Assert.True(booked.Succeeded, string.Join(", ", service.Texts(booked.Problems)));
    }

    [When(@"^""(\w+)"" tries to complete it$")]
    public Task TriesToComplete(string userName) => Completes(userName);

    [Then(@"^the completion is rejected with ""([^""]+)""$")]
    public void CompletionRejected(string message) => ExpectRejected(message);

    // --- Extending ---

    [Given(@"^""Camera"" with price (\d+\.\d\d) per day is lent to ""(\w+)"" Monday (\d\d:\d\d) to Wednesday (\d\d:\d\d) and it is Tuesday (\d\d:\d\d)$")]
    public async Task LentWithPrice(decimal price, string userName, string start, string end, string now)
    {
        await CameraAsync(r => r.Price = price);
        await LentAsync(userName, At("Monday", start), At("Wednesday", end));
        driver.Server.SetLocal(At("Tuesday", now));
    }

    [When(@"^""(\w+)"" extends the loan to (\w+) (\d\d:\d\d)$")]
    public async Task Extends(string userName, string day, string time)
    {
        await CreditAsync(userName, 100m);
        var end = (await DetailsAsync()).Booking.End;
        await ExtendAsync(userName, At(day, time, end), new ExtensionPayment(ExtensionPaymentKind.Wallet));
    }

    [Then(@"^the loan ends (\w+) (\d\d:\d\d) and its total is (\d+\.\d\d)$")]
    public async Task EndsWithTotal(string day, string time, decimal total)
    {
        ExpectSucceeded();
        var booking = (await DetailsAsync()).Booking;
        Assert.Equal((At(day, time, _endBefore), total), (booking.End, booking.Total));
    }

    [Given(@"^""Camera"" with 1 instance is lent to ""(\w+)"" until Wednesday (\d\d:\d\d) and booked by ""(\w+)"" Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task LentAndBooked(string userName, string end, string other, string start, string otherEnd)
    {
        var id = await LentAsync(userName, At("Monday", "10:00"), At("Wednesday", end));
        var booked = await BookAsync(other, At("Wednesday", start), At("Wednesday", otherEnd));
        Assert.True(booked.Succeeded, string.Join(", ", service.Texts(booked.Problems)));
        _loan = id;
    }

    [Then(@"^the extension is rejected with ""Camera is already booked Wednesday (\d\d:\d\d)–(\d\d:\d\d)""$")]
    public void RejectedWithConflict(string start, string end)
    {
        Assert.False(_result!.Succeeded, "The extension was saved.");
        Assert.Contains(_result.Problems, p => p is { Code: BookingProblemCode.Conflict, Resource: Camera }
            && p.From == At("Wednesday", start) && p.To == At("Wednesday", end));
    }

    [When(@"^""(\w+)"" tries to extend it$")]
    public async Task TriesToExtend(string userName) =>
        await ExtendAsync(userName, driver.Day(1, 8), new ExtensionPayment(ExtensionPaymentKind.Wallet));

    [Then(@"^the extension is rejected with ""loan has ended""$")]
    public void RejectedEnded() => ExpectRejected("loan has ended");

    // --- Payment of an extension ---

    [Given(@"^""(\w+)"" has a loan with total (\d+\.\d\d) paid from the wallet and the wallet has balance (\d+\.\d\d)$")]
    public async Task LoanPaidFromWallet(string userName, decimal total, decimal balance)
    {
        await CreditAsync(userName, total + balance);
        await LoanAsync(userName, At("Monday", "10:00"), At("Monday", "10:00").AddDays((double)(total / 10m)), useWallet: true);
        Assert.Equal(total, (await DetailsAsync()).Booking.Total);
    }

    [Given(@"^""(\w+)"" has a loan with total (\d+\.\d\d) and the wallet has balance (\d+\.\d\d)$")]
    public async Task LoanAndWallet(string userName, decimal total, decimal balance)
    {
        await LoanAsync(userName, At("Monday", "10:00"), At("Monday", "10:00").AddDays((double)(total / 10m)));
        await CreditAsync(userName, balance);
    }

    [When(@"^""(\w+)"" extends the loan so that its total is (\d+\.\d\d) and pays from the wallet$")]
    public async Task ExtendsPayingFromWallet(string userName, decimal total)
    {
        var booking = (await DetailsAsync()).Booking;
        await ExtendAsync(userName, booking.End.AddDays((double)((total - booking.Total) / 10m)), new ExtensionPayment(ExtensionPaymentKind.Wallet));
    }

    [Then(@"^the loan is ""paid"" with (\d+\.\d\d) from the wallet$")]
    public async Task PaidFromWallet(decimal amount)
    {
        ExpectSucceeded();
        var payment = (await DetailsAsync()).Payment!;
        Assert.Equal((PaymentStatus.Paid, amount), (payment.Status, payment.Wallet));
    }

    [Then(@"^the extension is rejected with ""wallet balance too low"" and the loan keeps its end$")]
    public async Task WalletTooLow()
    {
        Assert.False(_result!.Succeeded, "The extension was saved.");
        Assert.Contains(_result.Problems, p => p.Code == BookingProblemCode.WalletBalanceTooLow);
        Assert.Equal(_endBefore, (await DetailsAsync()).Booking.End);
    }

    [Given(@"^""(\w+)"" has a paid loan with total (\d+\.\d\d) and ""desk"" holds ""Book for others""$")]
    public async Task PaidLoan(string userName, decimal total)
    {
        var id = await LoanAsync(userName, At("Monday", "10:00"), At("Monday", "10:00").AddDays((double)(total / 10m)));
        await UserAsync("desk");
        var paid = await driver.WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(driver.Principal("desk"), id, true));
        Assert.True(paid.Succeeded, string.Join(", ", service.Texts(paid.Problems)));
    }

    [When(@"^""(\w+)"" extends the loan so that its total is (\d+\.\d\d) and records a manual payment with payment details ""([^""]+)""$")]
    public async Task ExtendsManually(string userName, decimal total, string details)
    {
        var booking = (await DetailsAsync()).Booking;
        await ExtendAsync(userName, booking.End.AddDays((double)((total - booking.Total) / 10m)), new ExtensionPayment(ExtensionPaymentKind.Manual, details));
    }

    [Then(@"^the loan is ""paid"" and shows the payment details ""([^""]+)""$")]
    public async Task PaidWithDetails(string details)
    {
        ExpectSucceeded();
        var payment = (await DetailsAsync()).Payment!;
        Assert.Equal((PaymentStatus.Paid, details), (payment.Status, payment.Details));
    }

    // --- Loans without a resource ---

    [Given(@"^""desk"" holds ""Book for others""$")]
    public Task DeskHoldsBookForOthers() => UserAsync("desk");

    private async Task CreateLoanAsync(string actor, string userName, DateTime start, DateTime end, IReadOnlyList<string> devices, decimal? price)
    {
        await UserAsync(actor);
        await UserAsync(userName);
        var request = new LoanRequest(driver.User(userName).Id, start, end, devices, price);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateLoanAsync(driver.Principal(actor), request));
        if (_result.Succeeded)
        {
            _loan = _result.Id;
        }
    }

    [When(@"^""(\w+)"" creates a loan without a resource for ""(\w+)"" Monday (\d\d:\d\d) to Friday (\d\d:\d\d) with the device ""([^""]+)"" and price (\d+\.\d\d)$")]
    public Task CreatesLoan(string actor, string userName, string start, string end, string device, decimal price) =>
        CreateLoanAsync(actor, userName, At("Monday", start), At("Friday", end), [device], price);

    [When(@"^""(\w+)"" creates a loan without a resource for ""(\w+)"" with the device ""([^""]+)"" and no price$")]
    public Task CreatesFreeLoan(string actor, string userName, string device) =>
        CreateLoanAsync(actor, userName, At("Monday", "10:00"), At("Friday", "10:00"), [device], null);

    [When(@"^""(\w+)"" creates a loan without a resource for ""(\w+)"" without devices$")]
    public Task CreatesWithoutDevices(string actor, string userName) =>
        CreateLoanAsync(actor, userName, At("Monday", "10:00"), At("Friday", "10:00"), [], null);

    [Then(@"^the loan of ""(\w+)"" shows ""([^""]+)"", total (\d+\.\d\d) and the state ""([^""]+)""$")]
    public async Task LoanOfUserShows(string userName, string device, decimal total, string state)
    {
        ExpectSucceeded();
        var details = await DetailsAsync(userName);
        Assert.Equal([device], details.Booking.Devices);
        Assert.Equal((total, State(state)), (details.Booking.Total, details.Loan!.State));
    }

    [Then(@"^the loan has total (\d+\.\d\d) and no payment status$")]
    public async Task FreeLoan(decimal total)
    {
        ExpectSucceeded();
        var details = await DetailsAsync();
        Assert.Equal(total, details.Booking.Total);
        Assert.Null(details.Payment);
    }

    [Then(@"^the loan is rejected with a message at the devices$")]
    public void LoanRejectedAtDevices() => RejectedAtDevices();

    [Given(@"^""(\w+)"" has a lent loan without a resource with total (\d+\.\d\d) until Friday (\d\d:\d\d)$")]
    public async Task LentWithoutResource(string userName, decimal total, string end)
    {
        await CreateLoanAsync("desk", userName, At("Monday", "10:00"), At("Friday", end), ["Soldering iron"], total);
        ExpectSucceeded();
        await HandOverAsync(_loan!.Value, At("Monday", "10:00"));
    }

    [When(@"^""(\w+)"" extends it to (\w+) (\d\d:\d\d) with the added amount (\d+\.\d\d) and records a manual payment$")]
    public async Task ExtendsWithAmount(string userName, string day, string time, decimal added)
    {
        var end = (await DetailsAsync()).Booking.End;
        await ExtendAsync(userName, At(day, time, end), new ExtensionPayment(ExtensionPaymentKind.Manual), added);
    }

    [Then(@"^the loan ends (\w+) (\d\d:\d\d) with total (\d+\.\d\d)$")]
    public Task EndsWithTotalAfter(string day, string time, decimal total) => EndsWithTotal(day, time, total);

    // --- Late fees ---

    [When(@"^a lendable resource is saved with a late fee of (-?\d+\.\d\d) per day$")]
    public async Task SavedWithLateFee(decimal fee)
    {
        var schedule = await AlwaysOpenAsync();
        var group = await driver.GroupAsync();
        var resource = new Resource
        {
            Name = "Tripod", Price = 1m, SlotMinutes = 60, Instances = 1, DefaultScheduleId = schedule, GroupId = group, BookableByAll = true,
            Lendable = true, LateFeeKind = LateFeeKind.Amount, LateFee = fee, LateFeeUnit = PriceUnit.Day,
        };
        _save = await driver.WithAsync<ResourceService, ResourceResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), resource));
    }

    [Then(@"^the save is rejected with a message at the late fee$")]
    public void RejectedAtLateFee()
    {
        Assert.False(_save!.Succeeded, "The resource was saved.");
        Assert.Contains(_save.Errors, e => e.Code == ResourceIssueCodes.LateFeeInvalid && e.Field == ResourceFields.LateFee);
    }

    [Given(@"^""Camera"" with the late fee (\d+\.\d\d) per day is lent to ""(\w+)"" until Monday (\d\d:\d\d)$")]
    public async Task LentWithLateFee(decimal fee, string userName, string end)
    {
        await CameraAsync(r => (r.LateFeeKind, r.LateFee, r.LateFeeUnit) = (LateFeeKind.Amount, fee, PriceUnit.Day));
        var until = At("Monday", end);
        await LentAsync(userName, until.AddDays(-3), until);
    }

    [Given(@"^""Camera"" with price (\d+\.\d\d) per day, slot length 1 day and the late fee factor (\d+(?:\.\d+)?) is lent to ""(\w+)"" until Monday (\d\d:\d\d)$")]
    public async Task LentWithFactor(decimal price, decimal factor, string userName, string end)
    {
        await CameraAsync(r => (r.Price, r.SlotMinutes, r.LateFeeKind, r.LateFee) = (price, 1440, LateFeeKind.Factor, factor));
        var until = At("Monday", end);
        await LentAsync(userName, until.AddDays(-1), until);
    }

    [When(@"^""(\w+)"" completes the loan (\w+) (\d\d:\d\d)((?: and waives the late fee)?)$")]
    public async Task CompletesAt(string userName, string day, string time, string waive)
    {
        await UserAsync(userName);
        driver.Server.SetLocal(At(day, time));
        _result = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.CompleteAsync(driver.Principal(userName), _loan!.Value, null, waiveLateFee: !string.IsNullOrEmpty(waive)));
    }

    [Then(@"^the loan shows the late fee (\d+\.\d\d)$")]
    public async Task ShowsLateFee(decimal fee)
    {
        ExpectSucceeded();
        Assert.Equal(fee, (await DetailsAsync()).Booking.LateFee);
    }

    [Then(@"^the loan shows no late fee$")]
    public async Task ShowsNoLateFee()
    {
        ExpectSucceeded();
        var booking = (await DetailsAsync()).Booking;
        Assert.Equal(LoanState.Returned, booking.LoanStateAt(driver.Day(0, 9).AddDays(7))!.Value);
        Assert.Equal(0m, booking.LateFee);
    }

    private int? _budget;

    [Given(@"^""Camera"" with the late fee (\d+\.\d\d) per day is lent to ""(\w+)"" until Monday (\d\d:\d\d), charged to a budget with (\d+\.\d\d) left$")]
    public async Task LentOnBudget(decimal fee, string userName, string end, decimal left)
    {
        await CameraAsync(r => (r.LateFeeKind, r.LateFee, r.LateFeeUnit) = (LateFeeKind.Amount, fee, PriceUnit.Day));
        await UserAsync(userName);
        var until = At("Monday", end);
        var start = until.AddDays(-3);
        var price = BookingPrice.For(new PriceRates(0m, 10m, 0m), start, until);
        var input = new Slotter.Budgets.BudgetInput("Photo project", null, await driver.AdminIdAsync(), [driver.User(userName).Id], price + left,
            new DateOnly(2030, 1, 1), new DateOnly(2030, 12, 31), false, Slotter.Budgets.BudgetPurposeMode.None);
        var created = await driver.WithAsync<Slotter.Budgets.BudgetService, Slotter.Budgets.BudgetResult>(async s => await s.CreateAsync(await driver.AdministratorAsync(), input));
        Assert.True(created.Succeeded, string.Join(", ", created.Problems.Select(p => p.Code)));
        _budget = created.Id;
        var booked = await BookAsync(userName, start, until, budgetId: _budget);
        Assert.True(booked.Succeeded, string.Join(", ", service.Texts(booked.Problems)));
        await HandOverAsync(_loan!.Value, start);
    }

    [Then(@"^the budget has (-?\d+\.\d\d) left$")]
    public async Task BudgetLeft(decimal left)
    {
        ExpectSucceeded();
        var details = await driver.WithAsync<Slotter.Budgets.BudgetService, Slotter.Budgets.BudgetDetails?>(async s =>
            await s.GetAsync(await driver.AdministratorAsync(), _budget!.Value));
        Assert.Equal(left, details!.Balance.Remaining);
    }

    // --- Overdue email ---

    [Given(@"^""(\w+)"" has a lent loan of ""Camera"" until Monday (\d\d:\d\d)$")]
    public async Task LentUntilMonday(string userName, string end)
    {
        var until = At("Monday", end);
        await LentAsync(userName, until.AddDays(-3), until);
    }

    [When(@"^it is Monday (\d\d:\d\d)$")]
    public async Task ItIs(string time)
    {
        driver.Server.SetLocal(At("Monday", time));
        await driver.Server.Services.GetServices<IHostedService>().OfType<BookingReminderService>().Single().SendDueAsync();
    }

    [Then(@"^""(\w+)"" has received one email ""loan overdue"" naming ""([^""]+)""$")]
    public void ReceivedOverdue(string userName, string resource)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.Type == EmailTypes.LoanOverdue);
        Assert.Equal($"{userName}@example.org", mail.To.Address);
        Assert.Contains(resource, mail.TextBody, StringComparison.Ordinal);
    }

    // --- History ---

    [When(@"^""(\w+)"" hands over the loan of ""(\w+)""$")]
    public async Task HandsOverLoanOf(string userName, string owner)
    {
        await HandOverFieldAndLoan("Device complete and working", owner);
        await HandsOverChecked(userName, "Device complete and working");
        ExpectSucceeded();
    }

    [Then(@"^the booking has a history entry ""handed over"" by ""(\w+)"" with the field values$")]
    public async Task HistoryEntry(string userName)
    {
        var entry = (await DetailsAsync()).History[0];
        Assert.Equal((BookingChangeKind.HandedOver, userName), (entry.Kind, entry.Actor!.UserName));
        Assert.Contains(entry.Fields, f => f.Field == BookingFields.HandOver && f.After.Single().StartsWith("Device complete and working", StringComparison.Ordinal));
    }
}
