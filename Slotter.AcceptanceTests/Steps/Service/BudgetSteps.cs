using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.OpeningHours;
using Slotter.Payments;
using Slotter.Budgets;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Budgets with a budget through <see cref="BudgetService"/>, charges through <see cref="BookingService"/>,
/// <see cref="EventRegistrationService"/> and <see cref="EventService"/>. Today is Monday 2030-01-14 09:00. A budget without a named
/// period runs through 2030 and is owned by "prof". Scenarios with dates in 2027 act on 2027-01-04 09:00. A booking "with total X" books
/// "Laser cutter" for one hour at X per hour; bookings follow each other from 12:00.
/// </summary>
[Binding]
[Scope(Feature = "budgets")]
public sealed class BudgetSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Laser = "Laser cutter";
    private static readonly DateTime In2027 = new(2027, 1, 4, 9, 0, 0);

    private readonly Dictionary<string, int> _budgets = [];
    private readonly Dictionary<decimal, int> _bookingsByTotal = [];
    private BudgetResult? _budgetResult;
    private BookingResult? _bookingResult;
    private EventResult? _eventResult;
    private int? _booking;
    private int? _event;
    private DateTime _next;
    private bool _in2027;
    private BudgetBalance? _before;
    private IReadOnlyList<string>? _offered;
    private List<BudgetChargeItem>? _charges;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions.Length == 0 ? [Permissions.BookResources] : permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private Task ActAsync(Func<Task> action) => _in2027 ? driver.Server.AtAsync(In2027, action) : action();

    private async Task<int> BudgetAsync(string name, decimal budget = 500m, IReadOnlyList<string>? members = null, DateOnly? first = null,
        DateOnly? last = null, bool mayOverdraw = false, string? creator = null, BudgetPurposeMode purposeMode = BudgetPurposeMode.Required)
    {
        var owner = await UserAsync("prof");
        var memberIds = new List<string>();
        foreach (var member in members ?? [])
        {
            memberIds.Add(member == "admin" ? await driver.AdminIdAsync() : await UserAsync(member));
        }

        var input = new BudgetInput(name, null, owner, memberIds, budget, first ?? new DateOnly(2030, 1, 1), last ?? new DateOnly(2030, 12, 31),
            mayOverdraw, purposeMode);
        var actor = creator is null ? await driver.AdministratorAsync() : driver.Principal(creator);
        var result = await driver.WithAsync<BudgetService, BudgetResult>(s => s.CreateAsync(actor, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return _budgets[name] = result.Id!.Value;
    }

    private int Budget(string name) => _budgets[name];

    private async Task<BudgetDetails> DetailsAsync(string name) =>
        (await driver.WithAsync<BudgetService, BudgetDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), Budget(name))))!;

    private async Task<BudgetBalance> BalanceAsync(string name) => (await DetailsAsync(name)).Balance;

    private static BudgetInput InputOf(Budget budget) =>
        new(budget.Name, budget.Description, budget.OwnerId, budget.Members.Select(m => m.UserId).ToList(), budget.Amount, budget.FirstDay,
            budget.LastDay, budget.MayOverdraw, budget.PurposeMode);

    private async Task<BudgetResult> ChangeAsync(string actor, string name, Func<BudgetInput, BudgetInput> change)
    {
        var budget = (await DetailsAsync(name)).Budget;
        return _budgetResult = await driver.WithAsync<BudgetService, BudgetResult>(s =>
            s.ChangeAsync(driver.Principal(actor), budget.Id, change(InputOf(budget))));
    }

    private async Task<BudgetResult> SaveNewAsync(Func<BudgetInput, BudgetInput> change, string? actor = null)
    {
        var input = change(new BudgetInput("Drone prototype", null, await UserAsync("prof"), [], 500m, new DateOnly(2030, 1, 1),
            new DateOnly(2030, 12, 31), false));
        var principal = actor is null ? await driver.AdministratorAsync() : driver.Principal(actor);
        return _budgetResult = await driver.WithAsync<BudgetService, BudgetResult>(s => s.CreateAsync(principal, input));
    }

    /// <summary>Sets the price of "Laser cutter", created open Monday–Friday 07:00–21:00 so events can use it in the morning.</summary>
    private async Task SetPriceAsync(decimal perHour)
    {
        if (!driver.ResourceNames.Contains(Laser))
        {
            var hours = new OpeningHoursSchedule { Name = "Long day" };
            for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
            {
                hours.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 7 * 60, EndMinute = 21 * 60 });
            }

            var schedule = await driver.CreateScheduleAsync(hours);
            await driver.CreateResourceAsync(Laser, configure: r => r.DefaultScheduleId = schedule);
        }

        await using var db = await driver.DbAsync();
        var laser = await db.Resources.SingleAsync(r => r.Id == driver.Resource(Laser));
        laser.Price = perHour;
        laser.PriceUnit = Slotter.Bookables.PriceUnit.Hour;
        await db.SaveChangesAsync();
    }

    /// <summary>The next free hour from 12:00 today; on later days once 18:00 is reached.</summary>
    private DateTime NextHour()
    {
        if (_next == default || _next.Hour >= 17)
        {
            _next = _next == default ? driver.Day(0, 12) : _next.Date.AddDays(1).AddHours(12);
        }
        else
        {
            _next = _next.AddHours(1);
        }

        return _next;
    }

    private async Task<BookingResult> BookAsync(string userName, decimal perHour, DateTime start, DateTime end, string? budget,
        string? purpose = "Print prototype")
    {
        await UserAsync(userName);
        await SetPriceAsync(perHour);
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(Laser), [], null,
            BudgetId: budget is null ? null : Budget(budget), BudgetPurpose: purpose);
        BookingResult? result = null;
        await ActAsync(async () =>
            result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request)));
        _bookingResult = result;
        if (result!.Succeeded)
        {
            _booking = result.Id;
        }

        return result;
    }

    private async Task<int> ChargedAsync(string userName, decimal total, string budget)
    {
        var start = NextHour();
        var result = await BookAsync(userName, total, start, start.AddHours(1), budget);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Reason}")));
        _bookingsByTotal[total] = result.Id!.Value;
        return result.Id.Value;
    }

    private async Task<Payment?> LatestPaymentAsync(int? bookingId = null, int? registrationId = null)
    {
        await using var db = await driver.DbAsync();
        return await db.Payments.AsNoTracking()
            .Where(p => bookingId != null ? p.BookingId == bookingId : p.EventRegistrationId == registrationId)
            .OrderByDescending(p => p.At).ThenByDescending(p => p.Id).FirstOrDefaultAsync();
    }

    private async Task ExpectPaidViaAsync(string budget, int? bookingId = null, int? registrationId = null)
    {
        var payment = await LatestPaymentAsync(bookingId, registrationId);
        Assert.NotNull(payment);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(Budget(budget), payment.BudgetId);
    }

    private async Task<Booking> BookingAsync(int id)
    {
        await using var db = await driver.DbAsync();
        return await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id);
    }

    private void ExpectBookingRejected(BookingProblemCode code, string? budget = null, decimal? amount = null)
    {
        Assert.NotNull(_bookingResult);
        Assert.False(_bookingResult.Succeeded, "The booking was saved.");
        Assert.Contains(_bookingResult.Problems, p => p.Code == code && (budget is null || p.Reason == budget) && (amount is null || p.Amount == amount));
    }

    private void ExpectBudgetRejected(BudgetProblemCode? code = null, string? field = null)
    {
        Assert.NotNull(_budgetResult);
        Assert.False(_budgetResult.Succeeded, "The budget was saved.");
        Assert.Contains(_budgetResult.Problems, p => (code is null || p.Code == code) && (field is null || p.Field == field));
    }

    private static decimal Amount(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private static DateOnly Day(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A workshop Tuesday 13:00–14:00 with one place, taken by "user1", and fee <paramref name="fee"/>.</summary>
    private async Task FullWorkshopAsync(decimal fee)
    {
        _event = await driver.CreateEventAsync(new EventInput("Drone workshop", null, driver.Day(1, 13), driver.Day(1, 14), 1, fee,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true)));
        await UserAsync("user1");
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(driver.Principal("user1"), _event.Value, new Dictionary<string, string?>(), true));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task JoinWaitingListAsync(string userName, string budget)
    {
        await UserAsync(userName);
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.JoinWaitingListAsync(driver.Principal(userName),
            _event!.Value, new Dictionary<string, string?>(), true, new RegistrationCharge(Budget(budget), "Workshop")));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}")));
    }

    private async Task<EventRegistration> RegistrationAsync(string userName)
    {
        var id = driver.User(userName).Id;
        await using var db = await driver.DbAsync();
        return await db.EventRegistrations.AsNoTracking().SingleAsync(r => r.EventId == _event && r.UserId == id);
    }

    private async Task<EventResult> SaveEventAsync(string actor, EventInput input)
    {
        EventResult? result = null;
        await driver.Server.AtAsync(input.Start.AddDays(-1), async () =>
            result = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(driver.Principal(actor), null, null, input, null)));
        _eventResult = result;
        _event = result!.Id;
        return result;
    }

    private async Task<Booking> EventBookingAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.Bookings.AsNoTracking().SingleAsync(b => b.EventId == _event);
    }

    // --- Permissions and budget data ---

    [When(@"^an authorized user opens the permission selection of a role$")]
    public void OpensSelection() => _offered = Permissions.Categories.Single(c => c.Key == "Budgets").Permissions;

    [Then(@"^the category ""Budgets"" offers ""([^""]+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public void CategoryOffers(string first, string second, string third)
    {
        Assert.Equal("Budgets", SlotterDriver.TextIn("en", "PermissionCategory_Budgets"));
        Assert.Equal(new[] { first, second, third }.Select(SlotterDriver.Permission), _offered);
    }

    [When(@"^a budget is saved with first day (\d{4}-\d\d-\d\d) and last day (\d{4}-\d\d-\d\d)$")]
    public Task SavedWithPeriod(string first, string last) => SaveNewAsync(i => i with { FirstDay = Day(first), LastDay = Day(last) });

    [When(@"^a budget is saved with amount (-?\d+\.\d\d)$")]
    public Task SavedWithBudget(string budget) => SaveNewAsync(i => i with { Amount = Amount(budget) });

    [Then(@"^the save is rejected with a message at the (period|amount)$")]
    public void RejectedAt(string field) =>
        ExpectBudgetRejected(field == "period" ? BudgetProblemCode.PeriodInvalid : BudgetProblemCode.AmountInvalid,
            field == "period" ? BudgetFields.Period : BudgetFields.Amount);

    // --- Creating and managing ---

    [Given(@"^""(\w+)"" holds ""Create budgets""$")]
    public Task HoldsCreate(string userName) => UserAsync(userName, Permissions.CreateBudgets);

    [Given(@"^""(\w+)"" holds ""Create budgets"" but not ""Allow budget overdrafts""$")]
    public Task HoldsCreateNotOverdraft(string userName) => UserAsync(userName, Permissions.CreateBudgets);

    [Given(@"^""(\w+)"" holds ""Manage budgets""$")]
    public async Task HoldsManage(string userName)
    {
        await UserAsync(userName, Permissions.ManageBudgets);
        if (!_budgets.ContainsKey("Drone prototype"))
        {
            await BudgetAsync("Drone prototype");
        }
    }

    [When(@"^""(\w+)"" creates ""([^""]+)"" with owner ""(\w+)"", member ""(\w+)"", amount (\d+\.\d\d) and period (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public async Task Creates(string actor, string name, string owner, string member, string budget, string first, string last)
    {
        var input = new BudgetInput(name, null, await UserAsync(owner), [await UserAsync(member)], Amount(budget), Day(first), Day(last), false);
        _budgetResult = await driver.WithAsync<BudgetService, BudgetResult>(s => s.CreateAsync(driver.Principal(actor), input));
        if (_budgetResult.Succeeded)
        {
            _budgets[name] = _budgetResult.Id!.Value;
        }
    }

    [Then(@"^the budget ""([^""]+)"" exists with these values and ""(\w+)"" as creator$")]
    public async Task ExistsWithValues(string name, string creator)
    {
        Assert.True(_budgetResult!.Succeeded, string.Join(", ", _budgetResult.Problems.Select(p => p.Code)));
        var details = await DetailsAsync(name);
        Assert.Equal(name, details.Budget.Name);
        Assert.Equal("prof", details.Owner?.UserName);
        Assert.Equal(["jdoe"], details.Members.Select(m => m.UserName));
        Assert.Equal(500m, details.Budget.Amount);
        Assert.Equal((new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)), (details.Budget.FirstDay, details.Budget.LastDay));
        Assert.Equal(creator, details.Creator?.UserName);
    }

    [When(@"^""(\w+)"" creates a budget with ""may be overdrawn"" on$")]
    public Task CreatesOverdrawn(string actor) => SaveNewAsync(i => i with { MayOverdraw = true }, actor);

    [Then(@"^the save is rejected$")]
    public void SaveRejected() => ExpectBudgetRejected(BudgetProblemCode.OverdraftNotAllowed);

    [Given(@"^""(\w+)"" holds only ""Create budgets"" and created ""([^""]+)""$")]
    public async Task CreatedByCreator(string userName, string name)
    {
        await UserAsync(userName, Permissions.CreateBudgets);
        await BudgetAsync(name, creator: userName);
    }

    [When(@"^""(\w+)"" tries to change its amount$")]
    public Task TriesToChangeBudget(string actor) => ChangeAsync(actor, "Drone prototype", i => i with { Amount = 800m });

    [Then(@"^the change is rejected$")]
    public async Task ChangeRejected()
    {
        ExpectBudgetRejected(BudgetProblemCode.NotAllowed);
        Assert.Equal(500m, (await DetailsAsync("Drone prototype")).Budget.Amount);
    }

    [When(@"^""(\w+)"" changes the amount of ""([^""]+)"" from (\d+\.\d\d) to (\d+\.\d\d)$")]
    public async Task ChangesBudget(string actor, string name, string from, string to)
    {
        Assert.Equal(Amount(from), (await DetailsAsync(name)).Budget.Amount);
        var result = await ChangeAsync(actor, name, i => i with { Amount = Amount(to) });
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^""([^""]+)"" has the amount (\d+\.\d\d)$")]
    public async Task HasBudget(string name, string budget) => Assert.Equal(Amount(budget), (await DetailsAsync(name)).Budget.Amount);

    [Given(@"^a booking is charged to ""([^""]+)""$")]
    public async Task BookingCharged(string name)
    {
        if (!_budgets.ContainsKey(name))
        {
            await BudgetAsync(name, members: ["jdoe"]);
        }

        await ChargedAsync("jdoe", 12m, name);
    }

    [When(@"^""(\w+)"" tries to delete ""([^""]+)""$")]
    public async Task TriesToDelete(string actor, string name)
    {
        await UserAsync(actor, Permissions.ManageBudgets);
        _budgetResult = await driver.WithAsync<BudgetService, BudgetResult>(s => s.DeleteAsync(driver.Principal(actor), Budget(name)));
    }

    [Then(@"^the deletion is rejected with ""the budget has charges""$")]
    public async Task DeletionRejected()
    {
        ExpectBudgetRejected(BudgetProblemCode.HasCharges);
        Assert.NotNull(await DetailsAsync("Drone prototype"));
    }

    [Then(@"^the budget has a history entry ""changed"" by ""(\w+)"" with field amount, old value (\d+\.\d\d) and new value (\d+\.\d\d)$")]
    public async Task HistoryEntry(string actor, string before, string after)
    {
        var entry = (await DetailsAsync("Drone prototype")).History.First();
        Assert.Equal(BudgetChangeKind.Changed, entry.Kind);
        Assert.Equal(actor, entry.Actor?.UserName);
        var field = Assert.Single(entry.Fields);
        Assert.Equal(BudgetHistory.Amount, field.Field);
        Assert.Equal([before], field.Before);
        Assert.Equal([after], field.After);
    }

    [Then(@"^the event log contains ""budget changed"" naming ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogChanged(string actor, string name)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Budgets && e.Type == EventTypes.Budgets.Changed);
        Assert.Equal(actor, entry.ActorName);
        Assert.Equal(name, entry.SubjectName);
    }

    // --- Charging bookings ---

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" with period (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public async Task MemberWithPeriod(string userName, string name, string first, string last)
    {
        _in2027 = true;
        await BudgetAsync(name, members: [userName], first: Day(first), last: Day(last));
    }

    [Given(@"^the same budget$")]
    public Task SameBudget() => MemberWithPeriod("jdoe", "Drone prototype", "2027-01-01", "2027-06-30");

    [Given(@"^""(\w+)"" is neither owner nor member of ""([^""]+)""$")]
    public async Task NotMember(string userName, string name)
    {
        await UserAsync(userName);
        if (!_budgets.ContainsKey(name))
        {
            _in2027 = true;
            await BudgetAsync(name, members: ["jdoe"], first: new DateOnly(2027, 1, 1), last: new DateOnly(2030, 12, 31));
        }
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" on (\d{4}-\d\d-\d\d) with total (\d+\.\d\d) and charges it to ""([^""]+)""$")]
    public async Task BooksOnWithTotal(string userName, string day, string total, string budget)
    {
        var start = Day(day).ToDateTime(new TimeOnly(13, 0));
        await BookAsync(userName, Amount(total), start, start.AddHours(1), budget);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" from (\d{4}-\d\d-\d\d) (\d\d:\d\d) to (\d{4}-\d\d-\d\d) (\d\d:\d\d) and charges it to ""([^""]+)""$")]
    public async Task BooksFromTo(string userName, string startDay, string startTime, string endDay, string endTime, string budget)
    {
        // Open around the clock, so only the budget's period can reject the booking over midnight.
        await SetPriceAsync(1m);
        var always = new OpeningHoursSchedule { Name = "Always" };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            always.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 0, EndMinute = 24 * 60 });
        }

        var schedule = await driver.CreateScheduleAsync(always);
        await using (var db = await driver.DbAsync())
        {
            (await db.Resources.SingleAsync(r => r.Id == driver.Resource(Laser))).DefaultScheduleId = schedule;
            await db.SaveChangesAsync();
        }

        await BookAsync(userName, 1m, Day(startDay).ToDateTime(TimeOnly.Parse(startTime)), Day(endDay).ToDateTime(TimeOnly.Parse(endTime)), budget);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" on (\d{4}-\d\d-\d\d) and charges it to ""([^""]+)""$")]
    public Task BooksOn(string userName, string day, string budget) => BooksOnWithTotal(userName, day, "12.00", budget);

    [Then(@"^the booking is saved and charged to ""([^""]+)""$")]
    public async Task SavedAndCharged(string budget)
    {
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => $"{p.Code} {p.Reason}")));
        Assert.Equal(Budget(budget), (await BookingAsync(_booking!.Value)).BudgetId);
    }

    [Then(@"^the booking is rejected with ""([^""]+): not available""$")]
    public void RejectedNotAvailable(string budget) => ExpectBookingRejected(BookingProblemCode.BudgetNotAvailable, budget);

    [Given(@"^""(\w+)"" is a member of ""([^""]+)""$")]
    public Task Member(string userName, string name) => BudgetAsync(name, members: [userName]);

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" with purpose setting ""(required|optional|none)""$")]
    public Task MemberWithPurposeSetting(string userName, string name, string setting) =>
        BudgetAsync(name, members: [userName], purposeMode: Enum.Parse<BudgetPurposeMode>(setting, ignoreCase: true));

    [Then(@"^the booking is charged to ""([^""]+)"" without purpose$")]
    public async Task ChargedWithoutPurpose(string budget)
    {
        await SavedAndCharged(budget);
        Assert.Null((await BookingAsync(_booking!.Value)).BudgetPurpose);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d), charges it to ""([^""]+)"" and leaves the purpose empty$")]
    public Task BooksWithoutPurpose(string userName, string total, string budget) =>
        BookAsync(userName, Amount(total), NextHour(), _next.AddHours(1), budget, purpose: " ");

    [Then(@"^the booking is rejected with a message at the purpose$")]
    public void RejectedAtPurpose()
    {
        ExpectBookingRejected(BookingProblemCode.PurposeRequired);
        Assert.Contains(_bookingResult!.Problems, p => p.Field == BookingFields.BudgetPurpose);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d) and charges it to ""([^""]+)"" with purpose ""([^""]+)""$")]
    public Task BooksWithPurpose(string userName, string total, string budget, string purpose) =>
        BookAsync(userName, Amount(total), NextHour(), _next.AddHours(1), budget, purpose);

    [Then(@"^the booking is ""paid via ([^""]+)""$")]
    public async Task BookingPaidVia(string budget)
    {
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => $"{p.Code} {p.Reason}")));
        await ExpectPaidViaAsync(budget, bookingId: _booking);
    }

    // --- Amount ---

    [Given(@"^""([^""]+)"" with amount (\d+\.\d\d) has charges of (\d+\.\d\d) and (\d+\.\d\d)$")]
    public async Task WithTwoCharges(string name, string budget, string first, string second)
    {
        await WithCharges(name, budget, first);
        await ChargedAsync("jdoe", Amount(second), name);
    }

    [Given(@"^""([^""]+)"" with amount (\d+\.\d\d) has charges of (\d+\.\d\d)$")]
    public async Task WithCharges(string name, string budget, string first)
    {
        await BudgetAsync(name, Amount(budget), members: ["jdoe"]);
        await ChargedAsync("jdoe", Amount(first), name);
    }

    [When(@"^the booking with (\d+\.\d\d) is cancelled$")]
    public async Task BookingCancelled(string total) => await driver.CancelBookingAsync(_bookingsByTotal[Amount(total)]);

    [Then(@"^""([^""]+)"" shows used (\d+\.\d\d) and remaining (\d+\.\d\d)$")]
    public async Task ShowsUsedRemaining(string name, string used, string remaining)
    {
        var balance = await BalanceAsync(name);
        Assert.Equal((Amount(used), Amount(remaining)), (balance.Used, balance.Remaining));
    }

    [When(@"^""(\w+)"" joins the waiting list of a workshop with fee (\d+\.\d\d) on ""([^""]+)""$")]
    public async Task JoinsWaitingList(string userName, string fee, string budget)
    {
        await FullWorkshopAsync(Amount(fee));
        await JoinWaitingListAsync(userName, budget);
    }

    [Then(@"^""([^""]+)"" shows used (\d+\.\d\d), reserved (\d+\.\d\d) and remaining (\d+\.\d\d)$")]
    public async Task ShowsUsedReservedRemaining(string name, string used, string reserved, string remaining)
    {
        var balance = await BalanceAsync(name);
        Assert.Equal((Amount(used), Amount(reserved), Amount(remaining)), (balance.Used, balance.Reserved, balance.Remaining));
    }

    [Given(@"^""([^""]+)"" with amount (\d+\.\d\d) has charges of (\d+\.\d\d) and the event ""([^""]+)"" on it$")]
    public async Task WithChargesAndEvent(string name, string budget, string charges, string eventName)
    {
        await BudgetAsync(name, Amount(budget), members: ["jdoe", "admin"]);
        await ChargedAsync("jdoe", Amount(charges), name);
        _event = await driver.CreateEventAsync(new EventInput(eventName, null, driver.Day(1, 13), driver.Day(1, 14), 5, 30m,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true), Budget(name)));
    }

    [When(@"^a participant's fee of (\d+\.\d\d) for ""([^""]+)"" is marked paid$")]
    public async Task FeeMarkedPaid(string fee, string eventName)
    {
        await UserAsync("anna");
        var registered = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(driver.Principal("anna"), _event!.Value, new Dictionary<string, string?>(), true));
        Assert.True(registered.Succeeded, string.Join(", ", registered.Problems.Select(p => p.Code)));
        var registration = await RegistrationAsync("anna");
        Assert.Equal(Amount(fee), registration.Fee);
        var admin = await driver.AdministratorAsync();
        var paid = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.SetPaidAsync(admin, registration.Id, true));
        Assert.True(paid.Succeeded, string.Join(", ", paid.Problems.Select(p => p.Code)));
    }

    [Then(@"^""([^""]+)"" shows income (\d+\.\d\d) and remaining (\d+\.\d\d)$")]
    public async Task ShowsIncome(string name, string income, string remaining)
    {
        var balance = await BalanceAsync(name);
        Assert.Equal((Amount(income), Amount(remaining)), (balance.Income, balance.Remaining));
    }

    [Given(@"^""([^""]+)"" has (\d+\.\d\d) remaining and may (not be|be) overdrawn$")]
    public Task HasRemaining(string name, string remaining, string may) =>
        BudgetAsync(name, Amount(remaining), members: ["jdoe"], mayOverdraw: may == "be");

    [When(@"^""(\w+)"" books with total (\d+\.\d\d) and charges it to ""([^""]+)""$")]
    public Task BooksWithTotal(string userName, string total, string budget) =>
        BookAsync(userName, Amount(total), NextHour(), _next.AddHours(1), budget);

    [Then(@"^the booking is rejected with ""([^""]+): budget exceeded \(remaining (\d+\.\d\d)\)""$")]
    public void RejectedBudget(string budget, string remaining) =>
        ExpectBookingRejected(BookingProblemCode.BudgetExceeded, budget, Amount(remaining));

    [Then(@"^the booking is saved and ""([^""]+)"" shows remaining (-?\d+\.\d\d)$")]
    public async Task SavedWithRemaining(string name, string remaining)
    {
        var result = _change ?? _bookingResult;
        Assert.True(result!.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Reason}")));
        Assert.Equal(Amount(remaining), (await BalanceAsync(name)).Remaining);
    }

    // --- Waiting lists ---

    [Given(@"^""(\w+)"" waits for a workshop with fee (\d+\.\d\d) reserved on ""([^""]+)""$")]
    public async Task WaitsReserved(string userName, string fee, string budget)
    {
        await BudgetAsync(budget, members: [userName]);
        await FullWorkshopAsync(Amount(fee));
        await JoinWaitingListAsync(userName, budget);
        _before = await BalanceAsync(budget);
        Assert.Equal(Amount(fee), _before.Reserved);
    }

    [When(@"^a place becomes free and ""(\w+)"" gets it$")]
    public async Task PlaceFree(string userName)
    {
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.CancelOwnAsync(driver.Principal("user1"), _event!.Value));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        Assert.Equal(EventRegistrationStatus.Registered, (await RegistrationAsync(userName)).Status);
    }

    [Then(@"^the registration of ""(\w+)"" is ""paid via ([^""]+)"" and ""\2"" shows (\d+\.\d\d) more used and (\d+\.\d\d) less reserved$")]
    public async Task PromotedPaidVia(string userName, string budget, string more, string less)
    {
        await ExpectPaidViaAsync(budget, registrationId: (await RegistrationAsync(userName)).Id);
        var balance = await BalanceAsync(budget);
        Assert.Equal(_before!.Used + Amount(more), balance.Used);
        Assert.Equal(_before.Reserved - Amount(less), balance.Reserved);
    }

    [When(@"^the workshop starts and ""(\w+)"" got no place$")]
    public async Task WorkshopStarts(string userName)
    {
        driver.Server.SetLocal(driver.Day(1, 13));
        await driver.WithAsync<EventRegistrationService, int>(s => s.ProcessAsync());
        Assert.Equal(EventRegistrationStatus.WaitingEnded, (await RegistrationAsync(userName)).Status);
    }

    [Then(@"^""([^""]+)"" no longer reserves the (\d+\.\d\d)$")]
    public async Task NoLongerReserves(string budget, string amount)
    {
        var balance = await BalanceAsync(budget);
        Assert.Equal(_before!.Reserved - Amount(amount), balance.Reserved);
        Assert.Equal(_before.Used, balance.Used);
    }

    // --- Changed bookings and members ---

    private BookingResult? _change;

    [Given(@"^""([^""]+)"" has (\d+\.\d\d) remaining and a charged booking of (\d+\.\d\d)$")]
    public async Task RemainingAndCharged(string name, string remaining, string charged)
    {
        // 8.00 per hour: 1.5 hours make the charged 12.00.
        await BudgetAsync(name, Amount(remaining) + Amount(charged), members: ["jdoe"]);
        var start = driver.Day(0, 13);
        var result = await BookAsync("jdoe", Amount(charged) / 1.5m, start, start.AddHours(1.5), name);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Reason}")));
    }

    [When(@"^""(\w+)"" extends the booking so that its total is (\d+\.\d\d)$")]
    public async Task Extends(string actor, string total)
    {
        await UserAsync(actor, Permissions.BookForOthers, Permissions.ViewBookings);
        var booking = await BookingAsync(_booking!.Value);
        var end = booking.Start.AddHours((double)(Amount(total) / booking.PricePerHour));
        var request = new BookingRequest(booking.UserId!, booking.Start, end, booking.ResourceId, [], booking.Note, BudgetId: booking.BudgetId,
            BudgetPurpose: booking.BudgetPurpose);
        _change = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(actor), booking.Id, booking.ChangedAt, request));
        Assert.True(_change.Succeeded, string.Join(", ", _change.Problems.Select(p => $"{p.Code} {p.Reason} {p.Issue}")));
        Assert.Equal(Amount(total), (await BookingAsync(booking.Id)).Total);
    }

    [Given(@"^""(\w+)"" has a booking charged to ""([^""]+)""$")]
    public async Task HasBookingCharged(string userName, string name)
    {
        await BudgetAsync(name, members: [userName]);
        await ChargedAsync(userName, 12m, name);
    }

    [When(@"^""(\w+)"" removes ""(\w+)"" from the members$")]
    public async Task RemovesMember(string actor, string userName)
    {
        await UserAsync(actor, Permissions.ManageBudgets);
        var id = driver.User(userName).Id;
        var result = await ChangeAsync(actor, "Drone prototype", i => i with { MemberIds = i.MemberIds.Where(m => m != id).ToList() });
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^the booking is still charged to ""([^""]+)""$")]
    public async Task StillCharged(string budget)
    {
        Assert.Equal(Budget(budget), (await BookingAsync(_booking!.Value)).BudgetId);
        await ExpectPaidViaAsync(budget, bookingId: _booking);
        Assert.Equal(12m, (await BalanceAsync(budget)).Used);
    }

    [Given(@"^""(\w+)"" has a booking on (\d{4}-\d\d-\d\d) charged to ""([^""]+)"" with period (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public async Task BookingOnInPeriod(string userName, string day, string name, string first, string last)
    {
        await MemberWithPeriod(userName, name, first, last);
        await BooksOn(userName, day, name);
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => $"{p.Code} {p.Reason}")));
    }

    [When(@"^""(\w+)"" moves the booking to (\d{4}-\d\d-\d\d)$")]
    public async Task MovesBooking(string actor, string day)
    {
        await UserAsync(actor, Permissions.BookForOthers, Permissions.ViewBookings);
        var booking = await BookingAsync(_booking!.Value);
        var start = Day(day).ToDateTime(TimeOnly.FromDateTime(booking.Start));
        var request = new BookingRequest(booking.UserId!, start, start + (booking.End - booking.Start), booking.ResourceId, [], booking.Note,
            BudgetId: booking.BudgetId, BudgetPurpose: booking.BudgetPurpose);
        BookingResult? result = null;
        await ActAsync(async () => result = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.ChangeAsync(driver.Principal(actor), booking.Id, booking.ChangedAt, request)));
        _bookingResult = result;
    }

    // --- Events on a budget ---

    [When(@"^an event with responsible ""(\w+)"" is saved on ""([^""]+)""$")]
    public async Task EventWithResponsible(string userName, string budget)
    {
        await SetPriceAsync(10m);
        var input = new EventInput("Drone workshop", null, driver.Day(1, 13), driver.Day(1, 14), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Use, 1)], BudgetId: Budget(budget));
        await SaveEventAsync(SlotterDriver.AdminName, input);
    }

    [Then(@"^the save is rejected with ""([^""]+): not available""$")]
    public void EventRejected(string budget)
    {
        Assert.False(_eventResult!.Succeeded, "The event was saved.");
        Assert.Contains(_eventResult.Problems, p => p.Code == EventProblemCode.Budget && p.Detail is { Code: BookingProblemCode.BudgetNotAvailable } d && d.Reason == budget);
    }

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" and ""Laser cutter"" costs (\d+\.\d\d) per hour$")]
    public async Task MemberAndPrice(string userName, string name, string price)
    {
        await UserAsync(userName, Permissions.ManageEvents, Permissions.BookResources);
        await BudgetAsync(name, members: [userName]);
        await SetPriceAsync(Amount(price));
    }

    [Given(@"^""Laser cutter"" costs (\d+\.\d\d) per hour$")]
    public Task Costs(string price) => SetPriceAsync(Amount(price));

    [When(@"^""(\w+)"" saves the event ""([^""]+)"" Monday (\d\d):00–(\d\d):00 using ""Laser cutter"" on ""([^""]+)""$")]
    public async Task SavesEventOnBudget(string userName, string eventName, int from, int to, string budget)
    {
        var input = new EventInput(eventName, null, driver.Day(7, from), driver.Day(7, to), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Use, 1)], BudgetId: Budget(budget));
        var result = await SaveEventAsync(userName, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}")));
    }

    [When(@"^an event Monday (\d\d):00–(\d\d):00 using ""Laser cutter"" is saved without budget$")]
    public async Task SavesEventWithoutBudget(int from, int to)
    {
        var input = new EventInput("Drone workshop", null, driver.Day(7, from), driver.Day(7, to), null, null, await driver.AdminIdAsync(),
            [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Use, 1)]);
        var result = await SaveEventAsync(SlotterDriver.AdminName, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}")));
    }

    [Then(@"^the event's booking has total (\d+\.\d\d) and is ""paid via ([^""]+)""$")]
    public async Task EventBookingCharged(string total, string budget)
    {
        var booking = await EventBookingAsync();
        Assert.Equal(Amount(total), booking.Total);
        Assert.Equal(Budget(budget), booking.BudgetId);
        await ExpectPaidViaAsync(budget, bookingId: booking.Id);
    }

    [Then(@"^the event's booking has total (\d+\.\d\d)$")]
    public async Task EventBookingTotal(string total)
    {
        var booking = await EventBookingAsync();
        Assert.Equal(Amount(total), booking.Total);
        Assert.Null(booking.BudgetId);
    }

    // --- Viewing ---

    [Given(@"^""(\w+)"" and ""(\w+)"" are members of ""([^""]+)"" and each has a charged booking$")]
    public async Task MembersWithBookings(string first, string second, string name)
    {
        await BudgetAsync(name, members: [first, second]);
        await ChargedAsync(first, 12m, name);
        await ChargedAsync(second, 12m, name);
    }

    [When(@"^""(\w+)"" opens the budget$")]
    public async Task OpensBudget(string userName)
    {
        if (!_budgets.ContainsKey("Drone prototype"))
        {
            await BudgetAsync("Drone prototype", members: ["jdoe"]);
        }

        _charges = await driver.WithAsync<BudgetService, List<BudgetChargeItem>?>(s =>
            s.GetChargesAsync(driver.Principal(userName), Budget("Drone prototype"), new BudgetChargeFilter()));
    }

    [Then(@"^the booking of ""(\w+)"" is listed and the booking of ""(\w+)"" is not$")]
    public void OwnListed(string listed, string hidden)
    {
        Assert.NotNull(_charges);
        Assert.Contains(_charges, c => c.User?.UserName == listed);
        Assert.DoesNotContain(_charges, c => c.User?.UserName == hidden);
    }

    [Given(@"^""(\w+)"" is neither owner, member nor creator of ""([^""]+)"" and holds no permission$")]
    public async Task Stranger(string userName, string name)
    {
        await driver.CreateUserAsync(userName, [], act: false);
        await BudgetAsync(name, members: ["jdoe"]);
    }

    [Then(@"^""not found"" is shown$")]
    public async Task NotFound()
    {
        Assert.Null(_charges);
        Assert.Null(await driver.WithAsync<BudgetService, BudgetDetails?>(s => s.GetAsync(driver.Principal("ben"), Budget("Drone prototype"))));
    }

    [Given(@"^""(\w+)"" owns ""([^""]+)""$")]
    public async Task Owns(string userName, string name)
    {
        Assert.Equal("prof", userName);
        await BudgetAsync(name);
    }

    [When(@"^an administrator deletes ""(\w+)""$")]
    public async Task AdminDeletes(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true));
        Assert.True(result.Succeeded);
    }

    [Then(@"^""([^""]+)"" still exists and shows the owner ""deleted user""$")]
    public async Task OwnerDeleted(string name)
    {
        var details = await DetailsAsync(name);
        Assert.Null(details.Budget.OwnerId);
        Assert.Null(details.Owner);
    }
}
