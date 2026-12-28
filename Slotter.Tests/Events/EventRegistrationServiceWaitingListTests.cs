using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;
using Slotter.Payments;
using Slotter.Users;
using Slotter.Wallets;

namespace Slotter.Tests.Events;

/// <summary>Waiting lists of <see cref="EventRegistrationService"/>: join, leave, notices of free places, end and removal.</summary>
public sealed class EventRegistrationServiceWaitingListTests : BookingTestBase
{
    private readonly EventService _events;
    private readonly EventRegistrationService _service;

    public EventRegistrationServiceWaitingListTests()
    {
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _service = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private static DateTime Tuesday => Monday.AddDays(1);

    private static readonly IReadOnlyDictionary<string, string?> NoAnswers = new Dictionary<string, string?>();

    private static EventInput Input(int? places = 1, decimal? fee = null, EventRegistrationInput? registration = null) =>
        new("Laser cutter introduction", null, At(Tuesday, "13:00"), At(Tuesday, "15:00"), places, fee, null, [],
            registration ?? new EventRegistrationInput(true));

    private async Task<int> CreateAsync(EventInput input)
    {
        var result = await _events.SaveAsync(Admin, null, null, input with { ResponsibleUserId = Assistant.Id }, null);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Field}")));
        return result.Id!.Value;
    }

    private async Task<EventResult> ChangeAsync(int id, EventInput input) =>
        await _events.SaveAsync(Admin, id, (await _events.GetAsync(Admin, id))!.ChangedAt, input with { ResponsibleUserId = Assistant.Id }, null);

    private async Task RegisterAsync(ApplicationUser user, int id) =>
        Assert.True((await _service.RegisterAsync(P(user), id, NoAnswers, true)).Succeeded);

    private async Task JoinAsync(ApplicationUser user, int id)
    {
        var result = await _service.JoinWaitingListAsync(P(user), id);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private List<EmailMessage> PlaceFreeMails() => F.Emails.Sent.Where(m => m.Type == EmailTypes.WaitingListPlaceFree).ToList();

    private async Task<EventRegistrationStatus?> StatusAsync(ApplicationUser user, int id) =>
        (await _service.GetPageAsync(P(user), id))?.Own?.Status;

    /// <summary>A full event with one place taken by Anna.</summary>
    private async Task<int> FullAsync(decimal? fee = null)
    {
        var id = await CreateAsync(Input(fee: fee));
        await RegisterAsync(Anna, id);
        return id;
    }

    private static async Task InCultureAsync(string culture, Func<Task> action)
    {
        var ui = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            await action();
        }
        finally
        {
            CultureInfo.CurrentUICulture = ui;
        }
    }

    [Fact]
    public async Task Join_full_event_confirms_and_logs()
    {
        await InitAsync();
        var id = await FullAsync(fee: 20m);
        F.Emails.Sent.Clear();

        await JoinAsync(Jdoe, id);

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.WaitingListJoined, "jdoe@example.org"), (mail.Type, mail.To.Address));
        Assert.DoesNotContain("Position", mail.TextBody);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListJoined);
        var page = (await _service.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((EventRegistrationStatus.Waiting, 1, (RegistrationProblemCode?)RegistrationProblemCode.AlreadyWaiting, true),
            (page.Own!.Status, page.Waiting, page.JoinProblem, page.CanLeaveWaitingList));
        Assert.Equal(RegistrationProblemCode.NoPlacesLeft, page.RegisterProblem);
        Assert.Equal(((decimal?)null, 0), (page.Own.Fee, page.Own.Answers.Count));
        var overview = Assert.Single(await _service.GetOverviewAsync(P(Jdoe), new EventOverviewFilter()));
        Assert.Equal(EventRegistrationStatus.Waiting, overview.Registration!.Value);
        var mine = Assert.Single(await _service.GetMineAsync(P(Jdoe), false));
        Assert.Equal(EventRegistrationStatus.Waiting, mine.Status);
        Assert.Equal(1, (await _events.GetAsync(Admin, id))!.Waiting);
        Assert.Equal(EventRegistrationStatus.Waiting, Assert.Single((await _service.GetPageAsync(Admin, id))!.Participants, p => p.User?.UserName == "jdoe").Status);
    }

    [Fact]
    public async Task Join_needs_no_answers_and_is_rejected_with_places_left_or_twice()
    {
        await InitAsync();
        var open = await CreateAsync(Input(places: 2));
        Assert.Equal(RegistrationProblemCode.PlacesLeft, Assert.Single((await _service.JoinWaitingListAsync(P(Jdoe), open)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.PlacesLeft, (await _service.GetPageAsync(P(Jdoe), open))!.JoinProblem);

        var quiz = new EventQuestionInput("I passed the online quiz", BookingAttributeType.Checkbox, true);
        var full = await CreateAsync(Input(registration: new EventRegistrationInput(true, Questions: [quiz])));
        Assert.True((await _service.RegisterAsync(P(Anna), full, new Dictionary<string, string?> { ["q1"] = "true" }, true)).Succeeded);

        await JoinAsync(Jdoe, full);
        Assert.Equal(RegistrationProblemCode.AlreadyWaiting, Assert.Single((await _service.JoinWaitingListAsync(P(Jdoe), full)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.AlreadyRegistered, Assert.Single((await _service.JoinWaitingListAsync(P(Anna), full)).Problems).Code);
    }

    [Fact]
    public async Task Leave_ends_the_entry_and_joining_again_works()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Ben, id);
        await JoinAsync(Jdoe, id);

        Assert.True((await _service.LeaveWaitingListAsync(P(Ben), id)).Succeeded);
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));
        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(Ben, id));
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListLeft);
        Assert.Equal(RegistrationProblemCode.NotWaiting, Assert.Single((await _service.LeaveWaitingListAsync(P(Ben), id)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.NotWaiting, Assert.Single((await _service.LeaveWaitingListAsync(P(AdminUser), id)).Problems).Code);
        Assert.Equal(EventRegistrationStatus.WaitingEnded, Assert.Single(await _service.GetMineAsync(P(Ben), true)).Status);
        Assert.Empty(await _service.GetMineAsync(P(Ben), false));

        await JoinAsync(Ben, id);
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Ben, id));
    }

    [Fact]
    public async Task Freed_place_notifies_everyone_waiting_once_and_the_first_to_register_gets_it()
    {
        await InitAsync();
        var id = await FullAsync(fee: 20m);
        await InCultureAsync("de", () => JoinAsync(Jdoe, id));
        await JoinAsync(Ben, id);
        F.Emails.Sent.Clear();

        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);
        Assert.Empty(PlaceFreeMails());
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));

        Assert.Equal(1, await _service.ProcessAsync());
        var mails = PlaceFreeMails();
        Assert.Equal(["ben@example.org", "jdoe@example.org"], mails.Select(m => m.To.Address).Order());
        Assert.Contains("frei", mails.Single(m => m.To.Address == "jdoe@example.org").Subject);
        var notified = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListNotified);
        Assert.Equal("2", notified.Details[EventDetailKeys.Count]);
        Assert.Equal(0, await _service.ProcessAsync());
        Assert.Equal(2, PlaceFreeMails().Count);

        F.Emails.Sent.Clear();
        await RegisterAsync(Ben, id);
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Ben, id));
        Assert.Equal(20m, (await _service.GetPageAsync(P(Ben), id))!.Own!.Fee);
        Assert.DoesNotContain(F.Emails.Sent, m => m.Type == EmailTypes.WaitingListEnded);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListRegistered);
        Assert.DoesNotContain(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListLeft);
        Assert.Equal(RegistrationProblemCode.NoPlacesLeft, Assert.Single((await _service.RegisterAsync(P(Jdoe), id, NoAnswers, true)).Problems).Code);
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));
        Assert.Equal(0, await _service.ProcessAsync());
    }

    [Fact]
    public async Task Removal_and_more_places_notify_again()
    {
        await InitAsync();
        var id = await FullAsync();
        foreach (var user in new[] { Jdoe, Ben, Assistant })
        {
            await JoinAsync(user, id);
        }

        var anna = (await _service.GetPageAsync(Admin, id))!.Participants.Single(p => p.User?.UserName == "anna");
        Assert.True((await _service.RemoveAsync(Admin, anna.RegistrationId, "Quiz not passed")).Succeeded);
        Assert.Equal(1, await _service.ProcessAsync());
        await RegisterAsync(Jdoe, id);
        Assert.Equal(0, await _service.ProcessAsync());

        Assert.True((await ChangeAsync(id, Input(places: 2))).Succeeded);
        Assert.Equal(1, await _service.ProcessAsync());
        Assert.True((await ChangeAsync(id, Input(places: null))).Succeeded);
        Assert.Equal(1, await _service.ProcessAsync());
        Assert.Equal(3, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Resources.WaitingListNotified));
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Ben, id));
    }

    [Fact]
    public async Task Deactivated_accounts_are_not_notified_and_stay()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Ben, id);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        await JoinAsync(Jdoe, id);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().SetDeactivatedAsync(Admin, Ben.Id, true)).Succeeded);

        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);
        F.Emails.Sent.Clear();
        Assert.Equal(1, await _service.ProcessAsync());

        Assert.Equal("jdoe@example.org", Assert.Single(PlaceFreeMails()).To.Address);
        var page = (await _service.GetPageAsync(Admin, id))!;
        Assert.Equal(EventRegistrationStatus.Waiting, page.Participants.Single(p => p.User?.UserName == "ben").Status);
    }

    [Fact]
    public async Task Start_ends_entries_and_informs_the_users()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Tuesday, "12:59"));
        Assert.Equal(0, await _service.ProcessAsync());
        F.Time.SetLocal(At(Tuesday, "13:00"));
        Assert.Equal(1, await _service.ProcessAsync());

        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(Jdoe, id));
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal(EmailTypes.WaitingListEnded, mail.Type);
        Assert.Contains("Registration closed.", mail.TextBody);
        var mine = Assert.Single(await _service.GetMineAsync(P(Jdoe), true));
        Assert.True(mine.RegistrationClosed);
        Assert.Equal(0, await _service.ProcessAsync());
    }

    [Fact]
    public async Task Registration_off_ends_entries()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        Assert.False((await ChangeAsync(id, Input(registration: EventRegistrationInput.Off))).Succeeded);
        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            // Free Anna's place, so only a waiting user is left.
            await db.EventRegistrations.Where(r => r.UserId == Anna.Id).ExecuteDeleteAsync();
        }

        F.Emails.Sent.Clear();

        Assert.True((await ChangeAsync(id, Input(registration: EventRegistrationInput.Off))).Succeeded);

        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(Jdoe, id));
        var mail = Assert.Single(F.Emails.Sent, m => m.Type == EmailTypes.WaitingListEnded);
        Assert.Equal("jdoe@example.org", mail.To.Address);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListLeft);
    }

    [Fact]
    public async Task Cancelled_event_ends_entries_with_the_reason()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        F.Emails.Sent.Clear();

        Assert.True((await _events.CancelAsync(Admin, id, (await _events.GetAsync(Admin, id))!.ChangedAt, "Trainer ill")).Succeeded);

        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(Jdoe, id));
        var mail = Assert.Single(F.Emails.Sent, m => m.To.Address == "jdoe@example.org");
        Assert.Equal(EmailTypes.WaitingListEnded, mail.Type);
        Assert.Contains("Trainer ill", mail.TextBody);
        Assert.Contains(F.Emails.Sent, m => m.Type == EmailTypes.EventRegistrationEventCancelled && m.To.Address == "anna@example.org");
        var left = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListLeft);
        Assert.Equal("Trainer ill", left.Details[EventDetailKeys.CancellationReason]);
        Assert.Equal("Trainer ill", Assert.Single(await _service.GetMineAsync(P(Jdoe), true)).CancellationReason);
    }

    [Fact]
    public async Task Managers_remove_entries_with_a_reason()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        var entry = (await _service.GetPageAsync(Admin, id))!.Participants.Single(p => p.User?.UserName == "jdoe");
        F.Emails.Sent.Clear();

        Assert.Equal(RegistrationProblemCode.NotAllowed,
            Assert.Single((await _service.RemoveFromWaitingListAsync(P(Ben), entry.RegistrationId, null)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.ReasonTooLong,
            Assert.Single((await _service.RemoveFromWaitingListAsync(Admin, entry.RegistrationId, new string('x', 501))).Problems).Code);
        Assert.True((await _service.RemoveFromWaitingListAsync(Admin, entry.RegistrationId, "Quiz not passed")).Succeeded);

        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(Jdoe, id));
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.WaitingListRemoved, "jdoe@example.org"), (mail.Type, mail.To.Address));
        Assert.Contains("Quiz not passed", mail.TextBody);
        Assert.Equal(RegistrationProblemCode.NotWaiting,
            Assert.Single((await _service.RemoveFromWaitingListAsync(Admin, entry.RegistrationId, null)).Problems).Code);
    }

    [Fact]
    public async Task Deleted_accounts_lose_entries_and_free_places_are_announced()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Ben, id);
        await JoinAsync(Jdoe, id);
        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();

        Assert.True((await users.DeleteAsync(Admin, Ben.Id, false)).Succeeded);
        Assert.Equal(1, (await _events.GetAsync(Admin, id))!.Waiting);

        Assert.True((await users.DeleteAsync(Admin, Anna.Id, false)).Succeeded);
        F.Emails.Sent.Clear();
        Assert.Equal(1, await _service.ProcessAsync());
        Assert.Equal("jdoe@example.org", Assert.Single(PlaceFreeMails()).To.Address);
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));
    }

    [Fact]
    public async Task Anonymizing_deletes_waiting_list_entries()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        Assert.Equal(2, await RegistrationAnonymizer.AnonymizeAsync(db, db.EventRegistrations.Where(r => r.EventId == id), default));
        await tx.CommitAsync();

        var row = Assert.Single(await db.EventRegistrations.AsNoTracking().Where(r => r.EventId == id).ToListAsync());
        Assert.Equal((EventRegistrationStatus.Registered, (string?)null), (row.Status, row.UserId));
    }

    [Fact]
    public async Task Place_taken_before_the_notice_is_not_announced()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);

        await RegisterAsync(Ben, id);

        Assert.Equal(0, await _service.ProcessAsync());
        Assert.Empty(PlaceFreeMails());
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));
    }

    [Fact]
    public async Task Free_places_are_kept_only_while_somebody_waits()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 3));
        await RegisterAsync(Anna, id);
        Assert.Equal(0, await _service.ProcessAsync());
        Assert.Null(await AnnouncedAsync(id));

        await RegisterAsync(Ben, id);
        await RegisterAsync(Assistant, id);
        await JoinAsync(Jdoe, id);
        Assert.True((await _service.CancelOwnAsync(P(Ben), id)).Succeeded);
        Assert.Equal(1, await _service.ProcessAsync());
        Assert.Equal(1, await AnnouncedAsync(id));

        Assert.True((await _service.LeaveWaitingListAsync(P(Jdoe), id)).Succeeded);
        Assert.Equal(0, await _service.ProcessAsync());
        Assert.Null(await AnnouncedAsync(id));
    }

    private async Task<int?> AnnouncedAsync(int id)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Events.Where(e => e.Id == id).Select(e => e.AnnouncedFreePlaces).SingleAsync();
    }

    [Fact]
    public async Task Entries_joined_with_a_payment_are_released_and_refunded_once()
    {
        await InitAsync();
        var id = await FullAsync(fee: 20m);
        await JoinAsync(Jdoe, id);
        var budget = new Slotter.Budgets.Budget { Name = "Drone prototype", OwnerId = Assistant.Id, Amount = 100m, FirstDay = DateOnly.FromDateTime(Monday), LastDay = DateOnly.FromDateTime(Monday).AddDays(30) };
        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            db.Budgets.Add(budget);
            var row = await db.EventRegistrations.SingleAsync(r => r.UserId == Jdoe.Id);
            (row.Fee, row.BudgetPurpose, row.Answers) = (20m, "Training", [new EventAnswer("Quiz", BookingAttributeType.Checkbox, "true")]);
            await db.SaveChangesAsync();
            row.BudgetId = budget.Id;
            WalletLedger.Add(db, Jdoe.Id, WalletTransactionKind.Credit, 20m, PaymentSubject.Registration(row.Id), null, F.Time.GetUtcNow().UtcDateTime);
            WalletLedger.Add(db, Jdoe.Id, WalletTransactionKind.Payment, 20m, PaymentSubject.Registration(row.Id), null, F.Time.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        await _service.ProcessAsync();
        Assert.Equal(0, await _service.ProcessAsync());

        await using var check = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var entry = await check.EventRegistrations.AsNoTracking().SingleAsync(r => r.UserId == Jdoe.Id);
        Assert.Equal((EventRegistrationStatus.Waiting, (decimal?)null, (int?)null, (string?)null, 0),
            (entry.Status, entry.Fee, entry.BudgetId, entry.BudgetPurpose, entry.Answers.Count));
        Assert.Equal(20m, await WalletLedger.BalanceAsync(check, Jdoe.Id, default));
        Assert.Equal(0m, await WalletLedger.PaidAsync(check, PaymentSubject.Registration(entry.Id), default));
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Wallets.Refund);
    }

    [Fact]
    public async Task Entries_with_payments_are_anonymized_and_cannot_be_marked_paid()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 2, fee: 10));
        await RegisterAsync(Anna, id);
        await RegisterAsync(Jdoe, id);
        var jdoe = (await _service.GetPageAsync(Admin, id))!.Participants.Single(p => p.User?.UserName == "jdoe").RegistrationId;
        Assert.True((await _service.SetPaidAsync(Admin, jdoe, true)).Succeeded);
        Assert.True((await _service.CancelOwnAsync(P(Jdoe), id)).Succeeded);
        await RegisterAsync(Ben, id);
        await JoinAsync(Jdoe, id);

        Assert.Equal(RegistrationProblemCode.NotFound, Assert.Single((await _service.SetPaidAsync(Admin, jdoe, false)).Problems).Code);

        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await RegistrationAnonymizer.AnonymizeAsync(db, db.EventRegistrations.Where(r => r.Id == jdoe), default);
        await tx.CommitAsync();

        var row = await db.EventRegistrations.AsNoTracking().SingleAsync(r => r.Id == jdoe);
        Assert.Equal((EventRegistrationStatus.WaitingEnded, (string?)null), (row.Status, row.UserId));
        Assert.True(await db.Payments.AnyAsync(p => p.EventRegistrationId == jdoe));
    }

    [Fact]
    public async Task Nothing_to_do_returns_without_changes()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);

        Assert.Equal(0, await _service.ProcessAsync());
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));
    }

    /// <summary>A cancellation and a registration at the same moment, each with its own connection, never exceed the places.</summary>
    [Fact]
    public async Task Concurrent_cancellation_and_registration_keep_the_places()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);

        await Task.WhenAll(
            Task.Run(async () =>
            {
                using var scope = F.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<EventRegistrationService>().CancelOwnAsync(P(Anna), id);
            }),
            Task.Run(async () =>
            {
                using var scope = F.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<EventRegistrationService>().RegisterAsync(P(Ben), id, NoAnswers, true);
            }));

        Assert.InRange((await _events.GetAsync(Admin, id))!.Registered, 0, 1);
    }
}
