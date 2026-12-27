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
using Slotter.Projects;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Projects with a budget through <see cref="ProjectService"/>, charges through <see cref="BookingService"/>,
/// <see cref="EventRegistrationService"/> and <see cref="EventService"/>. Today is Monday 2030-01-14 09:00. A project without a named
/// period runs through 2030 and is owned by "prof". Scenarios with dates in 2027 act on 2027-01-04 09:00. A booking "with total X" books
/// "Laser cutter" for one hour at X per hour; bookings follow each other from 12:00.
/// </summary>
[Binding]
[Scope(Feature = "projects")]
public sealed class ProjectSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Laser = "Laser cutter";
    private static readonly DateTime In2027 = new(2027, 1, 4, 9, 0, 0);

    private readonly Dictionary<string, int> _projects = [];
    private readonly Dictionary<decimal, int> _bookingsByTotal = [];
    private ProjectResult? _projectResult;
    private BookingResult? _bookingResult;
    private EventResult? _eventResult;
    private int? _booking;
    private int? _event;
    private DateTime _next;
    private bool _in2027;
    private ProjectBalance? _before;
    private IReadOnlyList<string>? _offered;
    private List<ProjectChargeItem>? _charges;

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

    private async Task<int> ProjectAsync(string name, decimal budget = 500m, IReadOnlyList<string>? members = null, DateOnly? first = null,
        DateOnly? last = null, bool mayOverdraw = false, string? creator = null, ProjectPurposeMode purposeMode = ProjectPurposeMode.Required)
    {
        var owner = await UserAsync("prof");
        var memberIds = new List<string>();
        foreach (var member in members ?? [])
        {
            memberIds.Add(member == "admin" ? await driver.AdminIdAsync() : await UserAsync(member));
        }

        var input = new ProjectInput(name, null, owner, memberIds, budget, first ?? new DateOnly(2030, 1, 1), last ?? new DateOnly(2030, 12, 31),
            mayOverdraw, purposeMode);
        var actor = creator is null ? await driver.AdministratorAsync() : driver.Principal(creator);
        var result = await driver.WithAsync<ProjectService, ProjectResult>(s => s.CreateAsync(actor, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return _projects[name] = result.Id!.Value;
    }

    private int Project(string name) => _projects[name];

    private async Task<ProjectDetails> DetailsAsync(string name) =>
        (await driver.WithAsync<ProjectService, ProjectDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), Project(name))))!;

    private async Task<ProjectBalance> BalanceAsync(string name) => (await DetailsAsync(name)).Balance;

    private static ProjectInput InputOf(Project project) =>
        new(project.Name, project.Description, project.OwnerId, project.Members.Select(m => m.UserId).ToList(), project.Budget, project.FirstDay,
            project.LastDay, project.MayOverdraw, project.PurposeMode);

    private async Task<ProjectResult> ChangeAsync(string actor, string name, Func<ProjectInput, ProjectInput> change)
    {
        var project = (await DetailsAsync(name)).Project;
        return _projectResult = await driver.WithAsync<ProjectService, ProjectResult>(s =>
            s.ChangeAsync(driver.Principal(actor), project.Id, change(InputOf(project))));
    }

    private async Task<ProjectResult> SaveNewAsync(Func<ProjectInput, ProjectInput> change, string? actor = null)
    {
        var input = change(new ProjectInput("Drone prototype", null, await UserAsync("prof"), [], 500m, new DateOnly(2030, 1, 1),
            new DateOnly(2030, 12, 31), false));
        var principal = actor is null ? await driver.AdministratorAsync() : driver.Principal(actor);
        return _projectResult = await driver.WithAsync<ProjectService, ProjectResult>(s => s.CreateAsync(principal, input));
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

    private async Task<BookingResult> BookAsync(string userName, decimal perHour, DateTime start, DateTime end, string? project,
        string? purpose = "Print prototype")
    {
        await UserAsync(userName);
        await SetPriceAsync(perHour);
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(Laser), [], null,
            ProjectId: project is null ? null : Project(project), ProjectPurpose: purpose);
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

    private async Task<int> ChargedAsync(string userName, decimal total, string project)
    {
        var start = NextHour();
        var result = await BookAsync(userName, total, start, start.AddHours(1), project);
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

    private async Task ExpectPaidViaAsync(string project, int? bookingId = null, int? registrationId = null)
    {
        var payment = await LatestPaymentAsync(bookingId, registrationId);
        Assert.NotNull(payment);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(Project(project), payment.ProjectId);
    }

    private async Task<Booking> BookingAsync(int id)
    {
        await using var db = await driver.DbAsync();
        return await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id);
    }

    private void ExpectBookingRejected(BookingProblemCode code, string? project = null, decimal? amount = null)
    {
        Assert.NotNull(_bookingResult);
        Assert.False(_bookingResult.Succeeded, "The booking was saved.");
        Assert.Contains(_bookingResult.Problems, p => p.Code == code && (project is null || p.Reason == project) && (amount is null || p.Amount == amount));
    }

    private void ExpectProjectRejected(ProjectProblemCode? code = null, string? field = null)
    {
        Assert.NotNull(_projectResult);
        Assert.False(_projectResult.Succeeded, "The project was saved.");
        Assert.Contains(_projectResult.Problems, p => (code is null || p.Code == code) && (field is null || p.Field == field));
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

    private async Task JoinWaitingListAsync(string userName, string project)
    {
        await UserAsync(userName);
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.JoinWaitingListAsync(driver.Principal(userName),
            _event!.Value, new Dictionary<string, string?>(), true, new RegistrationCharge(Project(project), "Workshop")));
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

    // --- Permissions and project data ---

    [When(@"^an authorized user opens the permission selection of a role$")]
    public void OpensSelection() => _offered = Permissions.Categories.Single(c => c.Key == "Projects").Permissions;

    [Then(@"^the category ""Projects"" offers ""([^""]+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public void CategoryOffers(string first, string second, string third)
    {
        Assert.Equal("Projects", SlotterDriver.TextIn("en", "PermissionCategory_Projects"));
        Assert.Equal(new[] { first, second, third }.Select(SlotterDriver.Permission), _offered);
    }

    [When(@"^a project is saved with first day (\d{4}-\d\d-\d\d) and last day (\d{4}-\d\d-\d\d)$")]
    public Task SavedWithPeriod(string first, string last) => SaveNewAsync(i => i with { FirstDay = Day(first), LastDay = Day(last) });

    [When(@"^a project is saved with budget (-?\d+\.\d\d)$")]
    public Task SavedWithBudget(string budget) => SaveNewAsync(i => i with { Budget = Amount(budget) });

    [Then(@"^the save is rejected with a message at the (period|budget)$")]
    public void RejectedAt(string field) =>
        ExpectProjectRejected(field == "period" ? ProjectProblemCode.PeriodInvalid : ProjectProblemCode.BudgetInvalid,
            field == "period" ? ProjectFields.Period : ProjectFields.Budget);

    // --- Creating and managing ---

    [Given(@"^""(\w+)"" holds ""Create projects""$")]
    public Task HoldsCreate(string userName) => UserAsync(userName, Permissions.CreateProjects);

    [Given(@"^""(\w+)"" holds ""Create projects"" but not ""Allow project overdrafts""$")]
    public Task HoldsCreateNotOverdraft(string userName) => UserAsync(userName, Permissions.CreateProjects);

    [Given(@"^""(\w+)"" holds ""Manage projects""$")]
    public async Task HoldsManage(string userName)
    {
        await UserAsync(userName, Permissions.ManageProjects);
        if (!_projects.ContainsKey("Drone prototype"))
        {
            await ProjectAsync("Drone prototype");
        }
    }

    [When(@"^""(\w+)"" creates ""([^""]+)"" with owner ""(\w+)"", member ""(\w+)"", budget (\d+\.\d\d) and period (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public async Task Creates(string actor, string name, string owner, string member, string budget, string first, string last)
    {
        var input = new ProjectInput(name, null, await UserAsync(owner), [await UserAsync(member)], Amount(budget), Day(first), Day(last), false);
        _projectResult = await driver.WithAsync<ProjectService, ProjectResult>(s => s.CreateAsync(driver.Principal(actor), input));
        if (_projectResult.Succeeded)
        {
            _projects[name] = _projectResult.Id!.Value;
        }
    }

    [Then(@"^the project ""([^""]+)"" exists with these values and ""(\w+)"" as creator$")]
    public async Task ExistsWithValues(string name, string creator)
    {
        Assert.True(_projectResult!.Succeeded, string.Join(", ", _projectResult.Problems.Select(p => p.Code)));
        var details = await DetailsAsync(name);
        Assert.Equal(name, details.Project.Name);
        Assert.Equal("prof", details.Owner?.UserName);
        Assert.Equal(["jdoe"], details.Members.Select(m => m.UserName));
        Assert.Equal(500m, details.Project.Budget);
        Assert.Equal((new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)), (details.Project.FirstDay, details.Project.LastDay));
        Assert.Equal(creator, details.Creator?.UserName);
    }

    [When(@"^""(\w+)"" creates a project with ""may be overdrawn"" on$")]
    public Task CreatesOverdrawn(string actor) => SaveNewAsync(i => i with { MayOverdraw = true }, actor);

    [Then(@"^the save is rejected$")]
    public void SaveRejected() => ExpectProjectRejected(ProjectProblemCode.OverdraftNotAllowed);

    [Given(@"^""(\w+)"" holds only ""Create projects"" and created ""([^""]+)""$")]
    public async Task CreatedByCreator(string userName, string name)
    {
        await UserAsync(userName, Permissions.CreateProjects);
        await ProjectAsync(name, creator: userName);
    }

    [When(@"^""(\w+)"" tries to change its budget$")]
    public Task TriesToChangeBudget(string actor) => ChangeAsync(actor, "Drone prototype", i => i with { Budget = 800m });

    [Then(@"^the change is rejected$")]
    public async Task ChangeRejected()
    {
        ExpectProjectRejected(ProjectProblemCode.NotAllowed);
        Assert.Equal(500m, (await DetailsAsync("Drone prototype")).Project.Budget);
    }

    [When(@"^""(\w+)"" changes the budget of ""([^""]+)"" from (\d+\.\d\d) to (\d+\.\d\d)$")]
    public async Task ChangesBudget(string actor, string name, string from, string to)
    {
        Assert.Equal(Amount(from), (await DetailsAsync(name)).Project.Budget);
        var result = await ChangeAsync(actor, name, i => i with { Budget = Amount(to) });
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^""([^""]+)"" has the budget (\d+\.\d\d)$")]
    public async Task HasBudget(string name, string budget) => Assert.Equal(Amount(budget), (await DetailsAsync(name)).Project.Budget);

    [Given(@"^a booking is charged to ""([^""]+)""$")]
    public async Task BookingCharged(string name)
    {
        if (!_projects.ContainsKey(name))
        {
            await ProjectAsync(name, members: ["jdoe"]);
        }

        await ChargedAsync("jdoe", 12m, name);
    }

    [When(@"^""(\w+)"" tries to delete ""([^""]+)""$")]
    public async Task TriesToDelete(string actor, string name)
    {
        await UserAsync(actor, Permissions.ManageProjects);
        _projectResult = await driver.WithAsync<ProjectService, ProjectResult>(s => s.DeleteAsync(driver.Principal(actor), Project(name)));
    }

    [Then(@"^the deletion is rejected with ""the project has charges""$")]
    public async Task DeletionRejected()
    {
        ExpectProjectRejected(ProjectProblemCode.HasCharges);
        Assert.NotNull(await DetailsAsync("Drone prototype"));
    }

    [Then(@"^the project has a history entry ""changed"" by ""(\w+)"" with field budget, old value (\d+\.\d\d) and new value (\d+\.\d\d)$")]
    public async Task HistoryEntry(string actor, string before, string after)
    {
        var entry = (await DetailsAsync("Drone prototype")).History.First();
        Assert.Equal(ProjectChangeKind.Changed, entry.Kind);
        Assert.Equal(actor, entry.Actor?.UserName);
        var field = Assert.Single(entry.Fields);
        Assert.Equal(ProjectHistory.Budget, field.Field);
        Assert.Equal([before], field.Before);
        Assert.Equal([after], field.After);
    }

    [Then(@"^the event log contains ""project changed"" naming ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogChanged(string actor, string name)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Projects && e.Type == EventTypes.Projects.Changed);
        Assert.Equal(actor, entry.ActorName);
        Assert.Equal(name, entry.SubjectName);
    }

    // --- Charging bookings ---

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" with period (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public async Task MemberWithPeriod(string userName, string name, string first, string last)
    {
        _in2027 = true;
        await ProjectAsync(name, members: [userName], first: Day(first), last: Day(last));
    }

    [Given(@"^the same project$")]
    public Task SameProject() => MemberWithPeriod("jdoe", "Drone prototype", "2027-01-01", "2027-06-30");

    [Given(@"^""(\w+)"" is neither owner nor member of ""([^""]+)""$")]
    public async Task NotMember(string userName, string name)
    {
        await UserAsync(userName);
        if (!_projects.ContainsKey(name))
        {
            _in2027 = true;
            await ProjectAsync(name, members: ["jdoe"], first: new DateOnly(2027, 1, 1), last: new DateOnly(2030, 12, 31));
        }
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" on (\d{4}-\d\d-\d\d) with total (\d+\.\d\d) and charges it to ""([^""]+)""$")]
    public async Task BooksOnWithTotal(string userName, string day, string total, string project)
    {
        var start = Day(day).ToDateTime(new TimeOnly(13, 0));
        await BookAsync(userName, Amount(total), start, start.AddHours(1), project);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" from (\d{4}-\d\d-\d\d) (\d\d:\d\d) to (\d{4}-\d\d-\d\d) (\d\d:\d\d) and charges it to ""([^""]+)""$")]
    public async Task BooksFromTo(string userName, string startDay, string startTime, string endDay, string endTime, string project)
    {
        // Open around the clock, so only the project's period can reject the booking over midnight.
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

        await BookAsync(userName, 1m, Day(startDay).ToDateTime(TimeOnly.Parse(startTime)), Day(endDay).ToDateTime(TimeOnly.Parse(endTime)), project);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" on (\d{4}-\d\d-\d\d) and charges it to ""([^""]+)""$")]
    public Task BooksOn(string userName, string day, string project) => BooksOnWithTotal(userName, day, "12.00", project);

    [Then(@"^the booking is saved and charged to ""([^""]+)""$")]
    public async Task SavedAndCharged(string project)
    {
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => $"{p.Code} {p.Reason}")));
        Assert.Equal(Project(project), (await BookingAsync(_booking!.Value)).ProjectId);
    }

    [Then(@"^the booking is rejected with ""([^""]+): not available""$")]
    public void RejectedNotAvailable(string project) => ExpectBookingRejected(BookingProblemCode.ProjectNotAvailable, project);

    [Given(@"^""(\w+)"" is a member of ""([^""]+)""$")]
    public Task Member(string userName, string name) => ProjectAsync(name, members: [userName]);

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" with purpose setting ""(required|optional|none)""$")]
    public Task MemberWithPurposeSetting(string userName, string name, string setting) =>
        ProjectAsync(name, members: [userName], purposeMode: Enum.Parse<ProjectPurposeMode>(setting, ignoreCase: true));

    [Then(@"^the booking is charged to ""([^""]+)"" without purpose$")]
    public async Task ChargedWithoutPurpose(string project)
    {
        await SavedAndCharged(project);
        Assert.Null((await BookingAsync(_booking!.Value)).ProjectPurpose);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d), charges it to ""([^""]+)"" and leaves the purpose empty$")]
    public Task BooksWithoutPurpose(string userName, string total, string project) =>
        BookAsync(userName, Amount(total), NextHour(), _next.AddHours(1), project, purpose: " ");

    [Then(@"^the booking is rejected with a message at the purpose$")]
    public void RejectedAtPurpose()
    {
        ExpectBookingRejected(BookingProblemCode.PurposeRequired);
        Assert.Contains(_bookingResult!.Problems, p => p.Field == BookingFields.ProjectPurpose);
    }

    [When(@"^""(\w+)"" books ""Laser cutter"" with total (\d+\.\d\d) and charges it to ""([^""]+)"" with purpose ""([^""]+)""$")]
    public Task BooksWithPurpose(string userName, string total, string project, string purpose) =>
        BookAsync(userName, Amount(total), NextHour(), _next.AddHours(1), project, purpose);

    [Then(@"^the booking is ""paid via ([^""]+)""$")]
    public async Task BookingPaidVia(string project)
    {
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems.Select(p => $"{p.Code} {p.Reason}")));
        await ExpectPaidViaAsync(project, bookingId: _booking);
    }

    // --- Budget ---

    [Given(@"^""([^""]+)"" with budget (\d+\.\d\d) has charges of (\d+\.\d\d) and (\d+\.\d\d)$")]
    public async Task WithTwoCharges(string name, string budget, string first, string second)
    {
        await WithCharges(name, budget, first);
        await ChargedAsync("jdoe", Amount(second), name);
    }

    [Given(@"^""([^""]+)"" with budget (\d+\.\d\d) has charges of (\d+\.\d\d)$")]
    public async Task WithCharges(string name, string budget, string first)
    {
        await ProjectAsync(name, Amount(budget), members: ["jdoe"]);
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
    public async Task JoinsWaitingList(string userName, string fee, string project)
    {
        await FullWorkshopAsync(Amount(fee));
        await JoinWaitingListAsync(userName, project);
    }

    [Then(@"^""([^""]+)"" shows used (\d+\.\d\d), reserved (\d+\.\d\d) and remaining (\d+\.\d\d)$")]
    public async Task ShowsUsedReservedRemaining(string name, string used, string reserved, string remaining)
    {
        var balance = await BalanceAsync(name);
        Assert.Equal((Amount(used), Amount(reserved), Amount(remaining)), (balance.Used, balance.Reserved, balance.Remaining));
    }

    [Given(@"^""([^""]+)"" with budget (\d+\.\d\d) has charges of (\d+\.\d\d) and the event ""([^""]+)"" on it$")]
    public async Task WithChargesAndEvent(string name, string budget, string charges, string eventName)
    {
        await ProjectAsync(name, Amount(budget), members: ["jdoe", "admin"]);
        await ChargedAsync("jdoe", Amount(charges), name);
        _event = await driver.CreateEventAsync(new EventInput(eventName, null, driver.Day(1, 13), driver.Day(1, 14), 5, 30m,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true), Project(name)));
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
        ProjectAsync(name, Amount(remaining), members: ["jdoe"], mayOverdraw: may == "be");

    [When(@"^""(\w+)"" books with total (\d+\.\d\d) and charges it to ""([^""]+)""$")]
    public Task BooksWithTotal(string userName, string total, string project) =>
        BookAsync(userName, Amount(total), NextHour(), _next.AddHours(1), project);

    [Then(@"^the booking is rejected with ""([^""]+): budget exceeded \(remaining (\d+\.\d\d)\)""$")]
    public void RejectedBudget(string project, string remaining) =>
        ExpectBookingRejected(BookingProblemCode.ProjectBudgetExceeded, project, Amount(remaining));

    [Then(@"^the booking is saved and ""([^""]+)"" shows remaining (-?\d+\.\d\d)$")]
    public async Task SavedWithRemaining(string name, string remaining)
    {
        var result = _change ?? _bookingResult;
        Assert.True(result!.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Reason}")));
        Assert.Equal(Amount(remaining), (await BalanceAsync(name)).Remaining);
    }

    // --- Waiting lists ---

    [Given(@"^""(\w+)"" waits for a workshop with fee (\d+\.\d\d) reserved on ""([^""]+)""$")]
    public async Task WaitsReserved(string userName, string fee, string project)
    {
        await ProjectAsync(project, members: [userName]);
        await FullWorkshopAsync(Amount(fee));
        await JoinWaitingListAsync(userName, project);
        _before = await BalanceAsync(project);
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
    public async Task PromotedPaidVia(string userName, string project, string more, string less)
    {
        await ExpectPaidViaAsync(project, registrationId: (await RegistrationAsync(userName)).Id);
        var balance = await BalanceAsync(project);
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
    public async Task NoLongerReserves(string project, string amount)
    {
        var balance = await BalanceAsync(project);
        Assert.Equal(_before!.Reserved - Amount(amount), balance.Reserved);
        Assert.Equal(_before.Used, balance.Used);
    }

    // --- Changed bookings and members ---

    private BookingResult? _change;

    [Given(@"^""([^""]+)"" has (\d+\.\d\d) remaining and a charged booking of (\d+\.\d\d)$")]
    public async Task RemainingAndCharged(string name, string remaining, string charged)
    {
        // 8.00 per hour: 1.5 hours make the charged 12.00.
        await ProjectAsync(name, Amount(remaining) + Amount(charged), members: ["jdoe"]);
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
        var request = new BookingRequest(booking.UserId!, booking.Start, end, booking.ResourceId, [], booking.Note, ProjectId: booking.ProjectId,
            ProjectPurpose: booking.ProjectPurpose);
        _change = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(actor), booking.Id, booking.ChangedAt, request));
        Assert.True(_change.Succeeded, string.Join(", ", _change.Problems.Select(p => $"{p.Code} {p.Reason} {p.Issue}")));
        Assert.Equal(Amount(total), (await BookingAsync(booking.Id)).Total);
    }

    [Given(@"^""(\w+)"" has a booking charged to ""([^""]+)""$")]
    public async Task HasBookingCharged(string userName, string name)
    {
        await ProjectAsync(name, members: [userName]);
        await ChargedAsync(userName, 12m, name);
    }

    [When(@"^""(\w+)"" removes ""(\w+)"" from the members$")]
    public async Task RemovesMember(string actor, string userName)
    {
        await UserAsync(actor, Permissions.ManageProjects);
        var id = driver.User(userName).Id;
        var result = await ChangeAsync(actor, "Drone prototype", i => i with { MemberIds = i.MemberIds.Where(m => m != id).ToList() });
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^the booking is still charged to ""([^""]+)""$")]
    public async Task StillCharged(string project)
    {
        Assert.Equal(Project(project), (await BookingAsync(_booking!.Value)).ProjectId);
        await ExpectPaidViaAsync(project, bookingId: _booking);
        Assert.Equal(12m, (await BalanceAsync(project)).Used);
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
            ProjectId: booking.ProjectId, ProjectPurpose: booking.ProjectPurpose);
        BookingResult? result = null;
        await ActAsync(async () => result = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.ChangeAsync(driver.Principal(actor), booking.Id, booking.ChangedAt, request)));
        _bookingResult = result;
    }

    // --- Events on a project ---

    [When(@"^an event with responsible ""(\w+)"" is saved on ""([^""]+)""$")]
    public async Task EventWithResponsible(string userName, string project)
    {
        await SetPriceAsync(10m);
        var input = new EventInput("Drone workshop", null, driver.Day(1, 13), driver.Day(1, 14), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Use, 1)], ProjectId: Project(project));
        await SaveEventAsync(SlotterDriver.AdminName, input);
    }

    [Then(@"^the save is rejected with ""([^""]+): not available""$")]
    public void EventRejected(string project)
    {
        Assert.False(_eventResult!.Succeeded, "The event was saved.");
        Assert.Contains(_eventResult.Problems, p => p.Code == EventProblemCode.Project && p.Detail is { Code: BookingProblemCode.ProjectNotAvailable } d && d.Reason == project);
    }

    [Given(@"^""(\w+)"" is a member of ""([^""]+)"" and ""Laser cutter"" costs (\d+\.\d\d) per hour$")]
    public async Task MemberAndPrice(string userName, string name, string price)
    {
        await UserAsync(userName, Permissions.ManageEvents, Permissions.BookResources);
        await ProjectAsync(name, members: [userName]);
        await SetPriceAsync(Amount(price));
    }

    [Given(@"^""Laser cutter"" costs (\d+\.\d\d) per hour$")]
    public Task Costs(string price) => SetPriceAsync(Amount(price));

    [When(@"^""(\w+)"" saves the event ""([^""]+)"" Monday (\d\d):00–(\d\d):00 using ""Laser cutter"" on ""([^""]+)""$")]
    public async Task SavesEventOnProject(string userName, string eventName, int from, int to, string project)
    {
        var input = new EventInput(eventName, null, driver.Day(7, from), driver.Day(7, to), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Use, 1)], ProjectId: Project(project));
        var result = await SaveEventAsync(userName, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}")));
    }

    [When(@"^an event Monday (\d\d):00–(\d\d):00 using ""Laser cutter"" is saved without project$")]
    public async Task SavesEventWithoutProject(int from, int to)
    {
        var input = new EventInput("Drone workshop", null, driver.Day(7, from), driver.Day(7, to), null, null, await driver.AdminIdAsync(),
            [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Use, 1)]);
        var result = await SaveEventAsync(SlotterDriver.AdminName, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}")));
    }

    [Then(@"^the event's booking has total (\d+\.\d\d) and is ""paid via ([^""]+)""$")]
    public async Task EventBookingCharged(string total, string project)
    {
        var booking = await EventBookingAsync();
        Assert.Equal(Amount(total), booking.Total);
        Assert.Equal(Project(project), booking.ProjectId);
        await ExpectPaidViaAsync(project, bookingId: booking.Id);
    }

    [Then(@"^the event's booking has total (\d+\.\d\d)$")]
    public async Task EventBookingTotal(string total)
    {
        var booking = await EventBookingAsync();
        Assert.Equal(Amount(total), booking.Total);
        Assert.Null(booking.ProjectId);
    }

    // --- Viewing ---

    [Given(@"^""(\w+)"" and ""(\w+)"" are members of ""([^""]+)"" and each has a charged booking$")]
    public async Task MembersWithBookings(string first, string second, string name)
    {
        await ProjectAsync(name, members: [first, second]);
        await ChargedAsync(first, 12m, name);
        await ChargedAsync(second, 12m, name);
    }

    [When(@"^""(\w+)"" opens the project$")]
    public async Task OpensProject(string userName)
    {
        if (!_projects.ContainsKey("Drone prototype"))
        {
            await ProjectAsync("Drone prototype", members: ["jdoe"]);
        }

        _charges = await driver.WithAsync<ProjectService, List<ProjectChargeItem>?>(s =>
            s.GetChargesAsync(driver.Principal(userName), Project("Drone prototype"), new ProjectChargeFilter()));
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
        await ProjectAsync(name, members: ["jdoe"]);
    }

    [Then(@"^""not found"" is shown$")]
    public async Task NotFound()
    {
        Assert.Null(_charges);
        Assert.Null(await driver.WithAsync<ProjectService, ProjectDetails?>(s => s.GetAsync(driver.Principal("ben"), Project("Drone prototype"))));
    }

    [Given(@"^""(\w+)"" owns ""([^""]+)""$")]
    public async Task Owns(string userName, string name)
    {
        Assert.Equal("prof", userName);
        await ProjectAsync(name);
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
        Assert.Null(details.Project.OwnerId);
        Assert.Null(details.Owner);
    }
}
