using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Budgets;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Budgets;

public sealed class BudgetServiceTests : BookingTestBase
{
    private readonly BudgetService _budgets;
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;
    private ApplicationUser _prof = null!, _creator = null!;

    public BudgetServiceTests()
    {
        _budgets = Scope.ServiceProvider.GetRequiredService<BudgetService>();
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
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Creators", [Permissions.CreateBudgets])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, _creator.Id)).Succeeded);
    }

    private BudgetInput Input(decimal budget = 500m, bool mayOverdraw = false, params ApplicationUser[] members) =>
        new("Drone prototype", "Funded budget", _prof.Id, (members.Length == 0 ? [Jdoe] : members).Select(m => m.Id).ToList(), budget,
            Day(Monday), Day(Monday.AddMonths(6)), mayOverdraw);

    private async Task<int> CreateBudgetAsync(BudgetInput input)
    {
        var result = await _budgets.CreateAsync(Admin, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task<BudgetBalance> BalanceAsync(int id) => (await _budgets.GetAsync(Admin, id))!.Balance;

    private static BookingRequest Charged(ApplicationUser user, DateTime start, int resource, int budget, string? purpose = "Print prototype") =>
        new(user.Id, start, start.AddHours(1), resource, [], BudgetId: budget, BudgetPurpose: purpose);

    private async Task<List<Payment>> PaymentsAsync(Func<Payment, bool> filter)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return (await db.Payments.AsNoTracking().OrderBy(p => p.Id).ToListAsync()).Where(filter).ToList();
    }

    [Fact]
    public async Task Creator_creates_but_cannot_change_and_manager_changes_with_history()
    {
        await SetUpAsync();
        var created = await _budgets.CreateAsync(P(_creator), Input());
        Assert.True(created.Succeeded);
        var id = created.Id!.Value;

        Assert.Equal(BudgetProblemCode.NotAllowed, Assert.Single((await _budgets.ChangeAsync(P(_creator), id, Input(budget: 600m))).Problems).Code);
        var creatorView = (await _budgets.GetAsync(P(_creator), id))!;
        Assert.Equal(BudgetAccess.Full, creatorView.Access);

        Assert.True((await _budgets.ChangeAsync(Admin, id, Input(budget: 600m))).Succeeded);
        var details = (await _budgets.GetAsync(Admin, id))!;
        Assert.Equal(600m, details.Budget.Amount);
        Assert.Equal([BudgetChangeKind.Changed, BudgetChangeKind.Created], details.History.Select(h => h.Kind));
        Assert.Equal(BudgetHistory.Amount, Assert.Single(details.History[0].Fields).Field);
        var events = await F.EventsAsync();
        Assert.Contains(events, e => e.Type == EventTypes.Budgets.Created);
        Assert.Contains(events, e => e.Type == EventTypes.Budgets.Changed);
    }

    [Fact]
    public async Task Invalid_input_and_overdraft_without_permission_are_rejected()
    {
        await SetUpAsync();
        var invalid = await _budgets.CreateAsync(Admin, Input(budget: -1m) with { Name = " ", OwnerId = null, LastDay = Day(Monday.AddDays(-1)) });
        Assert.Equivalent(new[] { BudgetProblemCode.NameRequired, BudgetProblemCode.OwnerRequired, BudgetProblemCode.AmountInvalid, BudgetProblemCode.PeriodInvalid },
            invalid.Problems.Select(p => p.Code));
        Assert.Equal(BudgetProblemCode.OverdraftNotAllowed,
            Assert.Single((await _budgets.CreateAsync(P(_creator), Input(mayOverdraw: true))).Problems).Code);
        Assert.False(await _budgets.CanSetOverdraftAsync(P(_creator)));
        Assert.True(await _budgets.CanCreateAsync(P(_creator)));
        Assert.False(await _budgets.CanCreateAsync(P(Jdoe)));
    }

    [Fact]
    public async Task Members_see_their_budgets_and_only_their_own_charges()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input(members: [Jdoe, Anna]));
        await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));
        await BookAsync(Anna, Charged(Anna, At(Monday, "15:00"), laser, id));

        Assert.True(await _budgets.HasOwnBudgetsAsync(Jdoe.Id));
        Assert.False(await _budgets.HasOwnBudgetsAsync(Ben.Id));
        Assert.Single(await _budgets.ListAsync(P(Jdoe), false, null));
        Assert.Empty(await _budgets.ListAsync(P(Ben), false, null));
        Assert.Null(await _budgets.GetAsync(P(Ben), id));

        var own = (await _budgets.GetChargesAsync(P(Jdoe), id, new BudgetChargeFilter(Anna.Id)))!;
        Assert.Equal("jdoe", Assert.Single(own).User!.UserName);
        Assert.Null(await _budgets.GetChargeUsersAsync(P(Jdoe), id));

        var all = (await _budgets.GetChargesAsync(P(_prof), id, new BudgetChargeFilter()))!;
        Assert.Equal(2, all.Count);
        var filtered = (await _budgets.GetChargesAsync(P(_prof), id, new BudgetChargeFilter(Anna.Id, Day(Monday), Day(Monday))))!;
        Assert.Equal(5m, Assert.Single(filtered).Amount);
        Assert.Empty((await _budgets.GetChargesAsync(P(_prof), id, new BudgetChargeFilter(From: Day(Monday.AddDays(1)))))!);
    }

    [Fact]
    public async Task Charged_booking_is_paid_via_the_budget_and_counts_until_cancelled()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input());
        var booking = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));

        var payment = Assert.Single(await PaymentsAsync(p => p.BookingId == booking));
        Assert.Equal((PaymentStatus.Paid, (int?)id), (payment.Status, payment.BudgetId));
        var details = (await Bookings.GetAsync(Admin, booking))!;
        Assert.Equal("Drone prototype", details.Payment!.Budget);
        Assert.False(details.CanSetPayment);
        Assert.Equal(BookingProblemCode.ChargedToBudget, Assert.Single((await Bookings.SetPaidAsync(P(Assistant), booking, false)).Problems).Code);
        Assert.Equal(new BudgetBalance(500m, 5m, 0m), await BalanceAsync(id));

        var page = (await Bookings.GetAllAsync(Admin, new BookingFilter(PaidViaBudget: true), 0, 10))!;
        Assert.Equal("Drone prototype", Assert.Single(page.Items).PaidVia);

        Assert.True((await Bookings.CancelAsync(Admin, booking)).Succeeded);
        Assert.Equal(500m, (await BalanceAsync(id)).Remaining);
        Assert.Equal(BudgetProblemCode.HasCharges, Assert.Single((await _budgets.DeleteAsync(Admin, id)).Problems).Code);
    }

    [Fact]
    public async Task Charge_needs_purpose_access_period_and_budget()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input(budget: 4m));

        Assert.Contains((await Bookings.CreateAsync(P(Jdoe), Charged(Jdoe, At(Monday, "13:00"), laser, id, " "))).Problems,
            p => p.Code == BookingProblemCode.PurposeRequired);
        var notMember = Assert.Single((await Bookings.CreateAsync(P(Anna), Charged(Anna, At(Monday, "13:00"), laser, id))).Problems);
        Assert.Equal((BookingProblemCode.BudgetNotAvailable, "Drone prototype"), (notMember.Code, notMember.Reason));
        var exceeded = Assert.Single((await Bookings.CreateAsync(P(Jdoe), Charged(Jdoe, At(Monday, "13:00"), laser, id))).Problems);
        Assert.Equal((BookingProblemCode.BudgetExceeded, 4m), (exceeded.Code, exceeded.Amount));

        var budgets = await Bookings.GetPaymentBudgetsAsync(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), 5m);
        Assert.False(Assert.Single(budgets).Selectable);
        Assert.Empty(await Bookings.GetPaymentBudgetsAsync(Anna.Id, At(Monday, "13:00"), At(Monday, "14:00"), 5m));
        Assert.Empty(await Bookings.GetPaymentBudgetsAsync(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), 0m));
    }

    [Fact]
    public async Task Purpose_setting_decides_whether_a_purpose_is_asked_and_stored()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var optional = await CreateBudgetAsync(Input() with { Name = "Optional", PurposeMode = BudgetPurposeMode.Optional });
        var none = await CreateBudgetAsync(Input() with { Name = "Without purpose", PurposeMode = BudgetPurposeMode.None });

        var empty = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, optional, " "));
        Assert.Contains((await Bookings.CreateAsync(P(Jdoe), Charged(Jdoe, At(Monday, "15:00"), laser, optional, new string('x', 201)))).Problems,
            p => p.Code == BookingProblemCode.PurposeTooLong);
        var dropped = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "15:00"), laser, none, new string('x', 201)));
        Assert.Equal([null, null], await PurposesAsync(empty, dropped));

        var changed = await ChangeAsync(Assistant, dropped, Charged(Jdoe, At(Monday, "16:00"), laser, optional, "Print prototype"));
        Assert.True(changed.Succeeded, string.Join(", ", changed.Problems.Select(p => p.Code)));
        Assert.Equal("Print prototype", (await PurposesAsync(dropped))[0]);

        var budgets = await Bookings.GetPaymentBudgetsAsync(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), 5m);
        Assert.Equal([BudgetPurposeMode.Optional, BudgetPurposeMode.None], budgets.Select(p => p.PurposeMode));

        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            null, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(none, "Training"))).Succeeded);
        Assert.Null((await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Purpose);

        Assert.True((await _budgets.ChangeAsync(Admin, none, Input() with { Name = "Without purpose", PurposeMode = (BudgetPurposeMode)9 })).Succeeded);
        var details = (await _budgets.GetAsync(Admin, none))!;
        Assert.Equal(BudgetPurposeMode.Required, details.Budget.PurposeMode);
        var change = Assert.Single(details.History[0].Fields);
        Assert.Equal((BudgetHistory.PurposeMode, "None", "Required"), (change.Field, Assert.Single(change.Before), Assert.Single(change.After)));
    }

    private async Task<List<string?>> PurposesAsync(params int[] bookings)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var purposes = await db.Bookings.AsNoTracking().Where(b => bookings.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.BudgetPurpose);
        return bookings.Select(b => purposes[b]).ToList();
    }

    [Fact]
    public async Task Overdraft_allows_a_negative_remaining_budget()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input(budget: 4m, mayOverdraw: true));
        await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));
        Assert.Equal(-1m, (await BalanceAsync(id)).Remaining);
    }

    [Fact]
    public async Task Staff_removes_a_charge_and_the_booking_is_not_paid()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input());
        var booking = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));

        var result = await ChangeAsync(Assistant, booking, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        Assert.Equal(PaymentStatus.NotPaid, (await PaymentsAsync(p => p.BookingId == booking)).Last().Status);
        Assert.Equal(0m, (await BalanceAsync(id)).Used);
        Assert.Contains((await Bookings.GetAsync(Admin, booking))!.History.SelectMany(h => h.Fields), f => f.Field == BookingFields.Budget);
    }

    [Fact]
    public async Task Waiting_list_entry_reserves_nothing_and_registering_charges()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input(members: [Jdoe, Anna]));
        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            1, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        Assert.True((await _registrations.RegisterAsync(P(Anna), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Succeeded);
        Assert.True((await _registrations.JoinWaitingListAsync(P(Jdoe), ev)).Succeeded);
        Assert.Equal(new BudgetBalance(500m, 20m), await BalanceAsync(id));
        var page = (await _registrations.GetPageAsync(Admin, ev))!;
        Assert.Equal("Drone prototype", page.Participants.Single(p => p.User!.UserName == "anna").Budget);
        var anna = page.Participants.Single(p => p.User!.UserName == "anna");
        Assert.Equal(RegistrationProblemCode.ChargedToBudget,
            Assert.Single((await _registrations.SetPaidAsync(Admin, anna.RegistrationId, false)).Problems).Code);

        Assert.True((await _registrations.CancelOwnAsync(P(Anna), ev)).Succeeded);
        Assert.Equal(new BudgetBalance(500m, 0m), await BalanceAsync(id));
        Assert.Equal(EventRegistrationStatus.Waiting, (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.Status);
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Succeeded);
        Assert.Equal(new BudgetBalance(500m, 20m), await BalanceAsync(id));
        var jdoe = (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!;
        Assert.Equal((EventRegistrationStatus.Registered, "Drone prototype"), (jdoe.Status, jdoe.Budget));
        var charges = (await _budgets.GetChargesAsync(Admin, id, new BudgetChargeFilter()))!;
        Assert.Contains(charges, c => c.State == BudgetChargeState.Released);
        Assert.Contains(charges, c => c.State == BudgetChargeState.Charged && c.User!.UserName == "jdoe");
    }

    [Fact]
    public async Task Registration_charge_needs_budget_and_a_fee()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input(budget: 10m));
        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            null, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        var problem = Assert.Single((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Problems);
        Assert.Equal((RegistrationProblemCode.Budget, BookingProblemCode.BudgetExceeded), (problem.Code, problem.Detail!.Code));
        Assert.False(Assert.Single(await _registrations.GetPaymentBudgetsAsync(P(Jdoe), ev)).Selectable);
        Assert.Empty(await _registrations.GetPaymentBudgetsAsync(P(Anna), ev));
    }

    [Fact]
    public async Task Event_on_a_budget_charges_its_bookings_and_counts_paid_fees_as_income()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input(members: [Assistant]));
        var input = new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), null, 30m, Assistant.Id,
            [new EventResourceInput(laser, EventResourceMode.Use, null)], new EventRegistrationInput(true), id);
        var saved = await _events.SaveAsync(Admin, null, null, input, null);
        Assert.True(saved.Succeeded, string.Join(", ", saved.Problems.Select(p => p.Code)));
        var ev = saved.Id!.Value;

        var booking = Assert.Single(await Bookings.GetEventBookingsAsync(Admin, ev));
        Assert.Equal((10m, "Drone prototype"), (booking.Total, booking.PaidVia));
        Assert.Equal(10m, (await BalanceAsync(id)).Used);
        Assert.Contains(await _events.GetBudgetChoicesAsync(Admin, Assistant.Id, input.Start, input.End, ev), p => p.Id == id && p.Remaining == 500m);

        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        var registration = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();
        Assert.True((await _registrations.SetPaidAsync(Admin, registration.RegistrationId, true)).Succeeded);
        Assert.Equal(new BudgetBalance(500m, 10m, 30m), await BalanceAsync(id));
        Assert.Contains((await _budgets.GetChargesAsync(Admin, id, new BudgetChargeFilter()))!, c => c.State == BudgetChargeState.Income && c.Amount == 30m);
        Assert.Contains((await _budgets.GetChargesAsync(Admin, id, new BudgetChargeFilter()))!, c => c.EventName == "Drone workshop");

        var summary = (await _events.GetAsync(Admin, ev))!;
        Assert.Equal("Drone prototype", summary.BudgetName);
        var removed = await _events.SaveAsync(Admin, ev, summary.ChangedAt, input with { BudgetId = null }, null);
        Assert.True(removed.Succeeded);
        Assert.Equal(0m, Assert.Single(await Bookings.GetEventBookingsAsync(Admin, ev)).Total);
        Assert.Equal(new BudgetBalance(500m, 0m, 0m), await BalanceAsync(id));
    }

    [Fact]
    public async Task Event_budget_must_be_available_to_the_responsible_user()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input());
        var result = await _events.SaveAsync(Admin, null, null, new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"),
            At(Monday.AddDays(1), "15:00"), null, null, Assistant.Id, [], null, id), null);
        var problem = Assert.Single(result.Problems);
        Assert.Equal((EventProblemCode.Budget, BookingProblemCode.BudgetNotAvailable), (problem.Code, problem.Detail!.Code));
    }

    [Fact]
    public async Task Budget_without_charges_is_deleted_and_account_deletion_clears_people()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input());
        var other = await CreateBudgetAsync(Input() with { Name = "Second" });
        Assert.True((await _budgets.DeleteAsync(Admin, other)).Succeeded);
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Budgets.Deleted);

        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            var participant = new BudgetDeletionParticipant();
            await participant.OnDeletingAsync(db, Jdoe, false, CancellationToken.None);
            await participant.OnDeletingAsync(db, _prof, false, CancellationToken.None);
        }

        var details = (await _budgets.GetAsync(Admin, id))!;
        Assert.Null(details.Budget.OwnerId);
        Assert.Empty(details.Budget.Members);
    }

    [Fact]
    public async Task Concurrent_charges_do_not_exceed_the_budget()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Printer");
        var id = await CreateBudgetAsync(Input(budget: 5m, members: [Jdoe, Anna]));

        async Task<BookingResult> BookInOwnScopeAsync(ApplicationUser user, int resource)
        {
            using var scope = F.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<BookingService>().CreateAsync(P(user), Charged(user, At(Monday, "13:00"), resource, id));
        }

        var results = await Task.WhenAll(BookInOwnScopeAsync(Jdoe, laser), BookInOwnScopeAsync(Anna, printer));
        Assert.Single(results, r => r.Succeeded);
        Assert.Contains(results.Single(r => !r.Succeeded).Problems, p => p.Code == BookingProblemCode.BudgetExceeded);
        Assert.Equal(0m, (await BalanceAsync(id)).Remaining);
    }

    [Fact]
    public async Task Kept_budget_needs_the_start_in_its_period_but_not_the_membership()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input());
        var booking = await BookAsync(Jdoe, Charged(Jdoe, At(Monday, "13:00"), laser, id));
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.PaymentChanged);
        Assert.True((await _budgets.ChangeAsync(Admin, id, Input(members: [Anna]))).Succeeded);

        var later = await ChangeAsync(Assistant, booking, Charged(Jdoe, At(Monday, "14:00"), laser, id));
        Assert.True(later.Succeeded, string.Join(", ", later.Problems.Select(p => p.Code)));
        var outside = await ChangeAsync(Assistant, booking, Charged(Jdoe, At(Monday.AddMonths(7), "14:00"), laser, id));
        var problem = Assert.Single(outside.Problems);
        Assert.Equal((BookingProblemCode.BudgetNotAvailable, "Drone prototype"), (problem.Code, problem.Reason));

        var removed = await ChangeAsync(Assistant, booking, new BookingRequest(Jdoe.Id, At(Monday, "14:00"), At(Monday, "15:00"), laser, []));
        Assert.True(removed.Succeeded);
        Assert.Equal(PaymentStatus.NotPaid, (await PaymentsAsync(p => p.BookingId == booking)).Last().Status);
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Bookings.PaymentChanged));
    }

    [Fact]
    public async Task Registering_again_without_a_budget_ends_the_charge()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input());
        var ev = (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"),
            null, 20m, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true, new RegistrationCharge(id, "Training"))).Succeeded);
        Assert.True((await _registrations.CancelOwnAsync(P(Jdoe), ev)).Succeeded);
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);

        var own = (await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!;
        Assert.Null(own.Budget);
        Assert.Equal(new BudgetBalance(500m, 0m, 0m), await BalanceAsync(id));
    }

    [Fact]
    public async Task Event_bookings_without_a_price_are_no_longer_charged()
    {
        await SetUpAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateBudgetAsync(Input(members: [Assistant]));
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
    public async Task Budget_change_is_in_the_event_history()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input(members: [Assistant]));
        var input = new EventInput("Drone workshop", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), null, null, Assistant.Id, [], null, id);
        var ev = (await _events.SaveAsync(Admin, null, null, input, null)).Id!.Value;
        var summary = (await _events.GetAsync(Admin, ev))!;
        Assert.True((await _events.SaveAsync(Admin, ev, summary.ChangedAt, input with { BudgetId = null }, null)).Succeeded);

        var field = Assert.Single((await _events.GetHistoryAsync(Admin, ev))!.First().Fields);
        Assert.Equal((EventHistory.Budget, "Drone prototype"), (field.Field, Assert.Single(field.Before)));
        Assert.Empty(field.After);
    }

    [Fact]
    public async Task Unknown_and_foreign_budgets_are_not_found()
    {
        await SetUpAsync();
        var id = await CreateBudgetAsync(Input());
        Assert.Null(await _budgets.GetAsync(P(Ben), id));
        Assert.Null(await _budgets.GetAsync(Admin, id + 100));
        Assert.Null(await _budgets.GetChargesAsync(P(Ben), id, new BudgetChargeFilter()));
        Assert.Null(await _budgets.GetChargeUsersAsync(P(Jdoe), id));
        Assert.Equal(BudgetProblemCode.NotFound, Assert.Single((await _budgets.ChangeAsync(Admin, id + 100, Input())).Problems).Code);
        Assert.Equal(BudgetProblemCode.NotFound, Assert.Single((await _budgets.DeleteAsync(Admin, id + 100)).Problems).Code);
        Assert.Equal(BudgetProblemCode.NotAllowed, Assert.Single((await _budgets.DeleteAsync(P(Jdoe), id)).Problems).Code);
        Assert.Equal(BudgetProblemCode.NotAllowed, Assert.Single((await _budgets.CreateAsync(P(Jdoe), Input())).Problems).Code);

        Assert.Equal(["Drone prototype"], (await _budgets.ListAsync(Admin, false, "drone")).Select(p => p.Name));
        Assert.Empty(await _budgets.ListAsync(Admin, false, "boat"));
        Assert.Empty(await _budgets.ListAsync(P(Ben), true, null));
        Assert.Contains(await _budgets.SearchUsersAsync("prof"), u => u.Id == _prof.Id);
        var users = (await _budgets.GetChargeUsersAsync(P(_prof), id))!;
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

        var input = Input(members: [Ben]) with { Name = new string('x', Budget.NameMaxLength + 1), Description = new string('x', Budget.DescriptionMaxLength + 1), OwnerId = Ben.Id };
        var problems = (await _budgets.CreateAsync(Admin, input)).Problems.Select(p => (p.Code, p.Field)).ToList();
        Assert.Contains((BudgetProblemCode.NameTooLong, BudgetFields.Name), problems);
        Assert.Contains((BudgetProblemCode.DescriptionTooLong, BudgetFields.Description), problems);
        Assert.Contains((BudgetProblemCode.UserInactive, BudgetFields.Owner), problems);
        Assert.Contains((BudgetProblemCode.UserInactive, BudgetFields.Members), problems);
    }
}
