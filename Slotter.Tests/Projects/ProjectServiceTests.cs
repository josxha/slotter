using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Projects;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Projects;

public sealed class ProjectServiceTests : BookingTestBase
{
    private readonly ProjectService _projects;
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;
    private ApplicationUser _prof = null!, _creator = null!;

    public ProjectServiceTests()
    {
        _projects = Scope.ServiceProvider.GetRequiredService<ProjectService>();
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private static readonly IReadOnlyDictionary<string, string?> NoAnswers = new Dictionary<string, string?>();

    private static DateOnly Day(DateTime at) => DateOnly.FromDateTime(at);

    private async Task SetUpAsync()
    {
        await InitAsync();
        _prof = await F.CreateUserAsync("prof", "Paula", "Prof", "prof@example.org");
        _creator = await F.CreateUserAsync("creator");
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Creators", [Permissions.CreateProjects])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, _creator.Id)).Succeeded);
    }

    private ProjectInput Input(decimal budget = 500m, bool mayOverdraw = false, params ApplicationUser[] members) =>
        new("Drone prototype", "Funded project", _prof.Id, (members.Length == 0 ? [Jdoe] : members).Select(m => m.Id).ToList(), budget,
            Day(Monday), Day(Monday.AddMonths(6)), mayOverdraw);

    private async Task<int> CreateProjectAsync(ProjectInput input)
    {
        var result = await _projects.CreateAsync(Admin, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task<ProjectBalance> BalanceAsync(int id) => (await _projects.GetAsync(Admin, id))!.Balance;

    private static BookingRequest Charged(ApplicationUser user, DateTime start, int resource, int project, string? purpose = "Print prototype") =>
        new(user.Id, start, start.AddHours(1), resource, [], ProjectId: project, ProjectPurpose: purpose);

    private async Task<List<Payment>> PaymentsAsync(Func<Payment, bool> filter)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return (await db.Payments.AsNoTracking().OrderBy(p => p.Id).ToListAsync()).Where(filter).ToList();
    }

    [Fact]
    public async Task Creator_creates_but_cannot_change_and_manager_changes_with_history()
    {
        await SetUpAsync();
        var created = await _projects.CreateAsync(P(_creator), Input());
        Assert.True(created.Succeeded);
        var id = created.Id!.Value;

        Assert.Equal(ProjectProblemCode.NotAllowed, Assert.Single((await _projects.ChangeAsync(P(_creator), id, Input(budget: 600m))).Problems).Code);
        var creatorView = (await _projects.GetAsync(P(_creator), id))!;
        Assert.Equal(ProjectAccess.Full, creatorView.Access);

        Assert.True((await _projects.ChangeAsync(Admin, id, Input(budget: 600m))).Succeeded);
        var details = (await _projects.GetAsync(Admin, id))!;
        Assert.Equal(600m, details.Project.Budget);
        Assert.Equal([ProjectChangeKind.Changed, ProjectChangeKind.Created], details.History.Select(h => h.Kind));
        Assert.Equal(ProjectHistory.Budget, Assert.Single(details.History[0].Fields).Field);
        var events = await F.EventsAsync();
        Assert.Contains(events, e => e.Type == EventTypes.Projects.Created);
        Assert.Contains(events, e => e.Type == EventTypes.Projects.Changed);
    }

    [Fact]
    public async Task Invalid_input_and_overdraft_without_permission_are_rejected()
    {
        await SetUpAsync();
        var invalid = await _projects.CreateAsync(Admin, Input(budget: -1m) with { Name = " ", OwnerId = null, LastDay = Day(Monday.AddDays(-1)) });
        Assert.Equivalent(new[] { ProjectProblemCode.NameRequired, ProjectProblemCode.OwnerRequired, ProjectProblemCode.BudgetInvalid, ProjectProblemCode.PeriodInvalid },
            invalid.Problems.Select(p => p.Code));
        Assert.Equal(ProjectProblemCode.OverdraftNotAllowed,
            Assert.Single((await _projects.CreateAsync(P(_creator), Input(mayOverdraw: true))).Problems).Code);
        Assert.False(await _projects.CanSetOverdraftAsync(P(_creator)));
        Assert.True(await _projects.CanCreateAsync(P(_creator)));
        Assert.False(await _projects.CanCreateAsync(P(Jdoe)));
    }

    [Fact]
    public async Task Members_see_their_projects_and_only_their_own_charges()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input(members: [Jdoe, Anna]));
        await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));
        await BookAsync(Anna, Charged(Anna, At(Monday, "15:00"), laser, id));

        Assert.True(await _projects.HasOwnProjectsAsync(Jdoe.Id));
        Assert.False(await _projects.HasOwnProjectsAsync(Ben.Id));
        Assert.Single(await _projects.ListAsync(P(Jdoe), false, null));
        Assert.Empty(await _projects.ListAsync(P(Ben), false, null));
        Assert.Null(await _projects.GetAsync(P(Ben), id));

        var own = (await _projects.GetChargesAsync(P(Jdoe), id, new ProjectChargeFilter(Anna.Id)))!;
        Assert.Equal("jdoe", Assert.Single(own).User!.UserName);
        Assert.Null(await _projects.GetChargeUsersAsync(P(Jdoe), id));

        var all = (await _projects.GetChargesAsync(P(_prof), id, new ProjectChargeFilter()))!;
        Assert.Equal(2, all.Count);
        var filtered = (await _projects.GetChargesAsync(P(_prof), id, new ProjectChargeFilter(Anna.Id, Day(Monday), Day(Monday))))!;
        Assert.Equal(5m, Assert.Single(filtered).Amount);
        Assert.Empty((await _projects.GetChargesAsync(P(_prof), id, new ProjectChargeFilter(From: Day(Monday.AddDays(1)))))!);
    }

    [Fact]
    public async Task Charged_booking_is_paid_via_the_project_and_counts_until_cancelled()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input());
        var booking = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));

        var payment = Assert.Single(await PaymentsAsync(p => p.BookingId == booking));
        Assert.Equal((PaymentStatus.Paid, (int?)id), (payment.Status, payment.ProjectId));
        var details = (await Bookings.GetAsync(Admin, booking))!;
        Assert.Equal("Drone prototype", details.Payment!.Project);
        Assert.False(details.CanSetPayment);
        Assert.Equal(BookingProblemCode.ChargedToProject, Assert.Single((await Bookings.SetPaidAsync(P(Assistant), booking, false)).Problems).Code);
        Assert.Equal(new ProjectBalance(500m, 5m, 0m), await BalanceAsync(id));

        var page = (await Bookings.GetAllAsync(Admin, new BookingFilter(PaidViaProject: true), 0, 10))!;
        Assert.Equal("Drone prototype", Assert.Single(page.Items).PaidVia);

        Assert.True((await Bookings.CancelAsync(Admin, booking)).Succeeded);
        Assert.Equal(500m, (await BalanceAsync(id)).Remaining);
        Assert.Equal(ProjectProblemCode.HasCharges, Assert.Single((await _projects.DeleteAsync(Admin, id)).Problems).Code);
    }

    [Fact]
    public async Task Charge_needs_purpose_access_period_and_budget()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input(budget: 4m));

        Assert.Contains((await Bookings.CreateAsync(P(Jdoe), Charged(Jdoe, At(Monday, "13:00"), laser, id, " "))).Problems,
            p => p.Code == BookingProblemCode.PurposeRequired);
        var notMember = Assert.Single((await Bookings.CreateAsync(P(Anna), Charged(Anna, At(Monday, "13:00"), laser, id))).Problems);
        Assert.Equal((BookingProblemCode.ProjectNotAvailable, "Drone prototype"), (notMember.Code, notMember.Reason));
        var exceeded = Assert.Single((await Bookings.CreateAsync(P(Jdoe), Charged(Jdoe, At(Monday, "13:00"), laser, id))).Problems);
        Assert.Equal((BookingProblemCode.ProjectBudgetExceeded, 4m), (exceeded.Code, exceeded.Amount));

        var projects = await Bookings.GetPaymentProjectsAsync(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), 5m);
        Assert.False(Assert.Single(projects).Selectable);
        Assert.Empty(await Bookings.GetPaymentProjectsAsync(Anna.Id, At(Monday, "13:00"), At(Monday, "14:00"), 5m));
        Assert.Empty(await Bookings.GetPaymentProjectsAsync(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), 0m));
    }

    [Fact]
    public async Task Purpose_setting_decides_whether_a_purpose_is_asked_and_stored()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var optional = await CreateProjectAsync(Input() with { Name = "Optional", PurposeMode = ProjectPurposeMode.Optional });
        var none = await CreateProjectAsync(Input() with { Name = "Without purpose", PurposeMode = ProjectPurposeMode.None });

        var empty = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, optional, " "));
        Assert.Contains((await Bookings.CreateAsync(P(Jdoe), Charged(Jdoe, At(Monday, "15:00"), laser, optional, new string('x', 201)))).Problems,
            p => p.Code == BookingProblemCode.PurposeTooLong);
        var dropped = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "15:00"), laser, none, new string('x', 201)));
        Assert.Equal([null, null], await PurposesAsync(empty, dropped));

        var changed = await ChangeAsync(Assistant, dropped, Charged(Jdoe, At(Monday, "16:00"), laser, optional, "Print prototype"));
        Assert.True(changed.Succeeded, string.Join(", ", changed.Problems.Select(p => p.Code)));
        Assert.Equal("Print prototype", (await PurposesAsync(dropped))[0]);

        var projects = await Bookings.GetPaymentProjectsAsync(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), 5m);
        Assert.Equal([ProjectPurposeMode.Optional, ProjectPurposeMode.None], projects.Select(p => p.PurposeMode));

        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            null, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(none, "Training"))).Succeeded);
        Assert.Null((await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Purpose);

        Assert.True((await _projects.ChangeAsync(Admin, none, Input() with { Name = "Without purpose", PurposeMode = (ProjectPurposeMode)9 })).Succeeded);
        var details = (await _projects.GetAsync(Admin, none))!;
        Assert.Equal(ProjectPurposeMode.Required, details.Project.PurposeMode);
        var change = Assert.Single(details.History[0].Fields);
        Assert.Equal((ProjectHistory.PurposeMode, "None", "Required"), (change.Field, Assert.Single(change.Before), Assert.Single(change.After)));
    }

    private async Task<List<string?>> PurposesAsync(params int[] bookings)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var purposes = await db.Bookings.AsNoTracking().Where(b => bookings.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.ProjectPurpose);
        return bookings.Select(b => purposes[b]).ToList();
    }

    [Fact]
    public async Task Overdraft_allows_a_negative_remaining_budget()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input(budget: 4m, mayOverdraw: true));
        await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));
        Assert.Equal(-1m, (await BalanceAsync(id)).Remaining);
    }

    [Fact]
    public async Task Staff_removes_a_charge_and_the_booking_is_not_paid()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input());
        var booking = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));

        var result = await ChangeAsync(Assistant, booking, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        Assert.Equal(PaymentStatus.NotPaid, (await PaymentsAsync(p => p.BookingId == booking)).Last().Status);
        Assert.Equal(0m, (await BalanceAsync(id)).Used);
        Assert.Contains((await Bookings.GetAsync(Admin, booking))!.History.SelectMany(h => h.Fields), f => f.Field == BookingFields.Project);
    }

    [Fact]
    public async Task Waiting_list_reserves_and_promotion_charges()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input(members: [Jdoe, Anna]));
        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            1, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        Assert.True((await _registrations.RegisterAsync(P(Anna), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Succeeded);
        Assert.True((await _registrations.JoinWaitingListAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Succeeded);
        Assert.Equal(new ProjectBalance(500m, 20m, 20m), await BalanceAsync(id));
        var page = (await _registrations.GetPageAsync(Admin, ev))!;
        Assert.Equal("Drone prototype", page.Participants.Single(p => p.User!.UserName == "anna").Project);
        var anna = page.Participants.Single(p => p.User!.UserName == "anna");
        Assert.Equal(RegistrationProblemCode.ChargedToProject,
            Assert.Single((await _registrations.SetPaidAsync(Admin, anna.RegistrationId, false)).Problems).Code);

        Assert.True((await _registrations.CancelOwnAsync(P(Anna), ev)).Succeeded);
        Assert.Equal(new ProjectBalance(500m, 20m, 0m), await BalanceAsync(id));
        var jdoe = (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!;
        Assert.Equal((EventRegistrationStatus.Registered, "Drone prototype"), (jdoe.Status, jdoe.Project));
        var charges = (await _projects.GetChargesAsync(Admin, id, new ProjectChargeFilter()))!;
        Assert.Contains(charges, c => c.State == ProjectChargeState.Released);
        Assert.Contains(charges, c => c.State == ProjectChargeState.Charged && c.User!.UserName == "jdoe");
    }

    [Fact]
    public async Task Registration_charge_needs_budget_and_a_fee()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input(budget: 10m));
        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            null, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        var problem = Assert.Single((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Problems);
        Assert.Equal((RegistrationProblemCode.Project, BookingProblemCode.ProjectBudgetExceeded), (problem.Code, problem.Detail!.Code));
        Assert.False(Assert.Single(await _registrations.GetPaymentProjectsAsync(P(Jdoe), ev)).Selectable);
        Assert.Empty(await _registrations.GetPaymentProjectsAsync(P(Anna), ev));
    }

    [Fact]
    public async Task Event_on_a_project_charges_its_bookings_and_counts_paid_fees_as_income()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input(members: [Assistant]));
        var input = new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), null, 30m, Assistant.Id,
            [new EventResourceInput(laser, EventResourceMode.Use, null)], new EventRegistrationInput(true), id);
        var saved = await _events.SaveAsync(Admin, null, null, input, null);
        Assert.True(saved.Succeeded, string.Join(", ", saved.Problems.Select(p => p.Code)));
        var ev = saved.Id!.Value;

        var booking = Assert.Single(await Bookings.GetEventBookingsAsync(Admin, ev));
        Assert.Equal((10m, "Drone prototype"), (booking.Total, booking.PaidVia));
        Assert.Equal(10m, (await BalanceAsync(id)).Used);
        Assert.Contains(await _events.GetProjectChoicesAsync(Admin, Assistant.Id, input.Start, input.End, ev), p => p.Id == id && p.Remaining == 500m);

        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        var registration = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();
        Assert.True((await _registrations.SetPaidAsync(Admin, registration.RegistrationId, true)).Succeeded);
        Assert.Equal(new ProjectBalance(500m, 10m, 0m, 30m), await BalanceAsync(id));
        Assert.Contains((await _projects.GetChargesAsync(Admin, id, new ProjectChargeFilter()))!, c => c.State == ProjectChargeState.Income && c.Amount == 30m);
        Assert.Contains((await _projects.GetChargesAsync(Admin, id, new ProjectChargeFilter()))!, c => c.EventName == "Drone workshop");

        var summary = (await _events.GetAsync(Admin, ev))!;
        Assert.Equal("Drone prototype", summary.ProjectName);
        var removed = await _events.SaveAsync(Admin, ev, summary.ChangedAt, input with { ProjectId = null }, null);
        Assert.True(removed.Succeeded);
        Assert.Equal(0m, Assert.Single(await Bookings.GetEventBookingsAsync(Admin, ev)).Total);
        Assert.Equal(new ProjectBalance(500m, 0m, 0m), await BalanceAsync(id));
    }

    [Fact]
    public async Task Event_project_must_be_available_to_the_responsible_user()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input());
        var result = await _events.SaveAsync(Admin, null, null, new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"),
            At(Monday.AddDays(1), "15:00"), null, null, Assistant.Id, [], null, id), null);
        var problem = Assert.Single(result.Problems);
        Assert.Equal((EventProblemCode.Project, BookingProblemCode.ProjectNotAvailable), (problem.Code, problem.Detail!.Code));
    }

    [Fact]
    public async Task Project_without_charges_is_deleted_and_account_deletion_clears_people()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input());
        var other = await CreateProjectAsync(Input() with { Name = "Second" });
        Assert.True((await _projects.DeleteAsync(Admin, other)).Succeeded);
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Projects.Deleted);

        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            var participant = new ProjectDeletionParticipant();
            await participant.OnDeletingAsync(db, Jdoe, false, CancellationToken.None);
            await participant.OnDeletingAsync(db, _prof, false, CancellationToken.None);
        }

        var details = (await _projects.GetAsync(Admin, id))!;
        Assert.Null(details.Project.OwnerId);
        Assert.Empty(details.Project.Members);
    }

    [Fact]
    public async Task Concurrent_charges_do_not_exceed_the_budget()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Printer");
        var id = await CreateProjectAsync(Input(budget: 5m, members: [Jdoe, Anna]));

        async Task<BookingResult> BookInOwnScopeAsync(ApplicationUser user, int resource)
        {
            using var scope = F.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<BookingService>().CreateAsync(P(user), Charged(user, At(Monday, "13:00"), resource, id));
        }

        var results = await Task.WhenAll(BookInOwnScopeAsync(Jdoe, laser), BookInOwnScopeAsync(Anna, printer));
        Assert.Single(results, r => r.Succeeded);
        Assert.Contains(results.Single(r => !r.Succeeded).Problems, p => p.Code == BookingProblemCode.ProjectBudgetExceeded);
        Assert.Equal(0m, (await BalanceAsync(id)).Remaining);
    }

    [Fact]
    public async Task Kept_project_needs_the_start_in_its_period_but_not_the_membership()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input());
        var booking = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.PaymentChanged);
        Assert.True((await _projects.ChangeAsync(Admin, id, Input(members: [Anna]))).Succeeded);

        var later = await ChangeAsync(Assistant, booking, Charged(Jdoe, At(Monday, "14:00"), laser, id));
        Assert.True(later.Succeeded, string.Join(", ", later.Problems.Select(p => p.Code)));
        var outside = await ChangeAsync(Assistant, booking, Charged(Jdoe, At(Monday.AddMonths(7), "14:00"), laser, id));
        var problem = Assert.Single(outside.Problems);
        Assert.Equal((BookingProblemCode.ProjectNotAvailable, "Drone prototype"), (problem.Code, problem.Reason));

        var removed = await ChangeAsync(Assistant, booking, new BookingRequest(Jdoe.Id, At(Monday, "14:00"), At(Monday, "15:00"), laser, []));
        Assert.True(removed.Succeeded);
        Assert.Equal(PaymentStatus.NotPaid, (await PaymentsAsync(p => p.BookingId == booking)).Last().Status);
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Bookings.PaymentChanged));
    }

    [Fact]
    public async Task Registering_again_without_a_project_ends_the_charge()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input());
        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            null, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Succeeded);
        Assert.True((await _registrations.CancelOwnAsync(P(Jdoe), ev)).Succeeded);
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);

        var own = (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!;
        Assert.Null(own.Project);
        Assert.Equal(new ProjectBalance(500m, 0m, 0m), await BalanceAsync(id));
    }

    [Fact]
    public async Task Event_bookings_without_a_price_are_no_longer_charged()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateProjectAsync(Input(members: [Assistant]));
        var input = new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), null, null, Assistant.Id,
            [new EventResourceInput(laser, EventResourceMode.Use, null)], null, id);
        var ev = (await _events.SaveAsync(Admin, null, null, input, null)).Id!.Value;
        Assert.Equal(10m, (await BalanceAsync(id)).Used);

        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            (await db.Resources.SingleAsync(r => r.Id == laser)).Price = 0m;
            await db.SaveChangesAsync();
        }

        var summary = (await _events.GetAsync(Admin, ev))!;
        var saved = await _events.SaveAsync(Admin, ev, summary.ChangedAt, input with { Name = "Drone workshop 2" }, null);
        Assert.True(saved.Succeeded, string.Join(", ", saved.Problems.Select(p => p.Code)));
        var booking = Assert.Single(await Bookings.GetEventBookingsAsync(Admin, ev));
        Assert.Null(booking.PaidVia);
        Assert.Equal(0m, (await BalanceAsync(id)).Used);
        Assert.Contains((await _events.GetHistoryAsync(Admin, ev))!, h => h.Fields.Any(f => f.Field == EventHistory.Name));
    }

    [Fact]
    public async Task Project_change_is_in_the_event_history()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input(members: [Assistant]));
        var input = new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), null, null, Assistant.Id, [], null, id);
        var ev = (await _events.SaveAsync(Admin, null, null, input, null)).Id!.Value;
        var summary = (await _events.GetAsync(Admin, ev))!;
        Assert.True((await _events.SaveAsync(Admin, ev, summary.ChangedAt, input with { ProjectId = null }, null)).Succeeded);

        var field = Assert.Single((await _events.GetHistoryAsync(Admin, ev))!.First().Fields);
        Assert.Equal((EventHistory.Project, "Drone prototype"), (field.Field, Assert.Single(field.Before)));
        Assert.Empty(field.After);
    }

    [Fact]
    public async Task Unknown_and_foreign_projects_are_not_found()
    {
        await SetUpAsync();
        var id = await CreateProjectAsync(Input());
        Assert.Null(await _projects.GetAsync(P(Ben), id));
        Assert.Null(await _projects.GetAsync(Admin, id + 100));
        Assert.Null(await _projects.GetChargesAsync(P(Ben), id, new ProjectChargeFilter()));
        Assert.Null(await _projects.GetChargeUsersAsync(P(Jdoe), id));
        Assert.Equal(ProjectProblemCode.NotFound, Assert.Single((await _projects.ChangeAsync(Admin, id + 100, Input())).Problems).Code);
        Assert.Equal(ProjectProblemCode.NotFound, Assert.Single((await _projects.DeleteAsync(Admin, id + 100)).Problems).Code);
        Assert.Equal(ProjectProblemCode.NotAllowed, Assert.Single((await _projects.DeleteAsync(P(Jdoe), id)).Problems).Code);
        Assert.Equal(ProjectProblemCode.NotAllowed, Assert.Single((await _projects.CreateAsync(P(Jdoe), Input())).Problems).Code);

        Assert.Equal(["Drone prototype"], (await _projects.ListAsync(Admin, false, "drone")).Select(p => p.Name));
        Assert.Empty(await _projects.ListAsync(Admin, false, "boat"));
        Assert.Empty(await _projects.ListAsync(P(Ben), true, null));
        Assert.Contains(await _projects.SearchUsersAsync("prof"), u => u.Id == _prof.Id);
        var users = (await _projects.GetChargeUsersAsync(P(_prof), id))!;
        Assert.Contains(users, u => u.Id == Jdoe.Id);
    }

    [Fact]
    public async Task Long_texts_and_inactive_accounts_are_rejected()
    {
        await SetUpAsync();
        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == Ben.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsDeactivated, true));
        }

        var input = Input(members: [Ben]) with { Name = new string('x', Project.NameMaxLength + 1), Description = new string('x', Project.DescriptionMaxLength + 1), OwnerId = Ben.Id };
        var problems = (await _projects.CreateAsync(Admin, input)).Problems.Select(p => (p.Code, p.Field)).ToList();
        Assert.Contains((ProjectProblemCode.NameTooLong, ProjectFields.Name), problems);
        Assert.Contains((ProjectProblemCode.DescriptionTooLong, ProjectFields.Description), problems);
        Assert.Contains((ProjectProblemCode.UserInactive, ProjectFields.Owner), problems);
        Assert.Contains((ProjectProblemCode.UserInactive, ProjectFields.Members), problems);
    }
}
