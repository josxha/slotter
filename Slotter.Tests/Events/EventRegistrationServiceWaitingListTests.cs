using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Events;

/// <summary>Waiting lists of <see cref="EventRegistrationService"/>: join, leave, promotion, end and removal.</summary>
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

    private async Task JoinAsync(ApplicationUser user, int id, IReadOnlyDictionary<string, string?>? answers = null)
    {
        var result = await _service.JoinWaitingListAsync(P(user), id, answers ?? NoAnswers, true);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task<int?> PositionAsync(ApplicationUser user, int id) => (await _service.GetPageAsync(P(user), id))!.Position;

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
    public async Task Join_full_event_confirms_with_position_and_logs()
    {
        await InitAsync();
        var id = await FullAsync();
        F.Emails.Sent.Clear();

        await JoinAsync(Jdoe, id);

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.WaitingListJoined, "jdoe@example.org"), (mail.Type, mail.To.Address));
        Assert.Contains("Position: 1", mail.TextBody);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListJoined);
        var page = (await _service.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((EventRegistrationStatus.Waiting, (int?)1, 1, (RegistrationProblemCode?)RegistrationProblemCode.AlreadyWaiting, true),
            (page.Own!.Status, page.Position, page.Waiting, page.JoinProblem, page.CanLeaveWaitingList));
        Assert.Equal(RegistrationProblemCode.AlreadyWaiting, page.RegisterProblem);
        var overview = Assert.Single(await _service.GetOverviewAsync(P(Jdoe), new EventOverviewFilter()));
        Assert.Equal((EventRegistrationStatus.Waiting, (int?)1), (overview.Registration!.Value, overview.Position));
        var mine = Assert.Single(await _service.GetMineAsync(P(Jdoe), false));
        Assert.Equal((EventRegistrationStatus.Waiting, (int?)1), (mine.Status, mine.Position));
        Assert.Equal(1, (await _events.GetAsync(Admin, id))!.Waiting);
        Assert.Equal(EventRegistrationStatus.Waiting, Assert.Single((await _service.GetPageAsync(Admin, id))!.Participants, p => p.User?.UserName == "jdoe").Status);
    }

    [Fact]
    public async Task Join_is_rejected_with_places_left_twice_or_without_required_answer()
    {
        await InitAsync();
        var open = await CreateAsync(Input(places: 2));
        Assert.Equal(RegistrationProblemCode.PlacesLeft,
            Assert.Single((await _service.JoinWaitingListAsync(P(Jdoe), open, NoAnswers, true)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.PlacesLeft, (await _service.GetPageAsync(P(Jdoe), open))!.JoinProblem);

        var quiz = new EventQuestionInput("I passed the online quiz", BookingAttributeType.Checkbox, true);
        var full = await CreateAsync(Input(registration: new EventRegistrationInput(true, Questions: [quiz])));
        Assert.True((await _service.RegisterAsync(P(Anna), full, new Dictionary<string, string?> { ["q1"] = "true" }, true)).Succeeded);
        var missing = Assert.Single((await _service.JoinWaitingListAsync(P(Jdoe), full, NoAnswers, true)).Problems);
        Assert.Equal((RegistrationProblemCode.Answer, "Attribute:q1"), (missing.Code, missing.Field));

        await JoinAsync(Jdoe, full, new Dictionary<string, string?> { ["q1"] = "true" });
        Assert.Equal(RegistrationProblemCode.AlreadyWaiting,
            Assert.Single((await _service.JoinWaitingListAsync(P(Jdoe), full, NoAnswers, true)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.AlreadyRegistered,
            Assert.Single((await _service.JoinWaitingListAsync(P(Anna), full, NoAnswers, true)).Problems).Code);
    }

    [Fact]
    public async Task Order_by_joining_leave_moves_up_and_joining_again_goes_to_the_end()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Ben, id);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        await JoinAsync(Jdoe, id);
        Assert.Equal((1, 2), ((await PositionAsync(Ben, id))!.Value, (await PositionAsync(Jdoe, id))!.Value));

        Assert.True((await _service.LeaveWaitingListAsync(P(Ben), id)).Succeeded);
        Assert.Equal(1, await PositionAsync(Jdoe, id));
        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(Ben, id));
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListLeft);
        Assert.Equal(RegistrationProblemCode.NotWaiting, Assert.Single((await _service.LeaveWaitingListAsync(P(Ben), id)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.NotWaiting, Assert.Single((await _service.LeaveWaitingListAsync(P(AdminUser), id)).Problems).Code);
        Assert.Equal(EventRegistrationStatus.WaitingEnded, Assert.Single(await _service.GetMineAsync(P(Ben), true)).Status);
        Assert.Empty(await _service.GetMineAsync(P(Ben), false));

        F.Time.Advance(TimeSpan.FromMinutes(1));
        await JoinAsync(Ben, id);
        Assert.Equal((1, 2), ((await PositionAsync(Jdoe, id))!.Value, (await PositionAsync(Ben, id))!.Value));
    }

    [Fact]
    public async Task Own_cancellation_promotes_the_first_in_the_entry_language()
    {
        await InitAsync();
        var id = await FullAsync(fee: 20m);
        await InCultureAsync("de", () => JoinAsync(Jdoe, id));
        F.Time.Advance(TimeSpan.FromMinutes(1));
        await JoinAsync(Ben, id);
        Assert.True((await ChangeAsync(id, Input(fee: 25m))).Succeeded);
        F.Emails.Sent.Clear();

        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);

        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Jdoe, id));
        Assert.Equal(1, await PositionAsync(Ben, id));
        var promoted = Assert.Single(F.Emails.Sent, m => m.Type == EmailTypes.WaitingListPromoted);
        Assert.Equal("jdoe@example.org", promoted.To.Address);
        Assert.Contains("frei geworden", promoted.Subject);
        Assert.Contains("20,00", promoted.TextBody);
        Assert.Contains(F.Emails.Sent, m => m.Type == EmailTypes.EventRegistrationNotice && m.To.Address == "assistant@example.org");
        Assert.Equal(20m, (await _service.GetPageAsync(P(Jdoe), id))!.Own!.Fee);
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.WaitingListPromoted);
        Assert.Equal("anna", entry.ActorName);
    }

    [Fact]
    public async Task Removal_and_more_places_promote_in_order()
    {
        await InitAsync();
        var id = await FullAsync();
        foreach (var user in new[] { Jdoe, Ben, Assistant })
        {
            await JoinAsync(user, id);
            F.Time.Advance(TimeSpan.FromMinutes(1));
        }

        var anna = (await _service.GetPageAsync(Admin, id))!.Participants.Single(p => p.User?.UserName == "anna");
        Assert.True((await _service.RemoveAsync(Admin, anna.RegistrationId, "Quiz not passed")).Succeeded);
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Jdoe, id));

        Assert.True((await ChangeAsync(id, Input(places: 2))).Succeeded);
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Ben, id));
        Assert.Equal(1, await PositionAsync(Assistant, id));

        Assert.True((await ChangeAsync(id, Input(places: null))).Succeeded);
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Assistant, id));
        Assert.Equal(3, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Resources.WaitingListPromoted));
    }

    [Fact]
    public async Task Deactivated_accounts_are_skipped_and_stay()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Ben, id);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        await JoinAsync(Jdoe, id);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().SetDeactivatedAsync(Admin, Ben.Id, true)).Succeeded);

        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);

        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Jdoe, id));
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
            // Free Anna's place without promotion, so only a waiting user is left.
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
    public async Task Moved_event_informs_waiting_users()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        F.Emails.Sent.Clear();

        Assert.True((await ChangeAsync(id, Input() with { Start = At(Tuesday, "14:00"), End = At(Tuesday, "16:00") })).Succeeded);

        Assert.Equal(["anna@example.org", "jdoe@example.org"],
            F.Emails.Sent.Where(m => m.Type == EmailTypes.EventMoved).Select(m => m.To.Address).Order());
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
    public async Task Deleted_accounts_lose_entries_and_free_places_are_filled()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Ben, id);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        await JoinAsync(Jdoe, id);
        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();

        Assert.True((await users.DeleteAsync(Admin, Ben.Id, false)).Succeeded);
        Assert.Equal(1, await PositionAsync(Jdoe, id));

        Assert.True((await users.DeleteAsync(Admin, Anna.Id, false)).Succeeded);
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(Jdoe, id));
        Assert.Equal(1, await _service.ProcessAsync());
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Jdoe, id));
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
    public async Task Place_freed_by_a_deleted_account_goes_to_the_waiting_list_before_a_new_registration()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Anna.Id, false)).Succeeded);

        var result = await _service.RegisterAsync(P(Ben), id, NoAnswers, true);

        Assert.Equal(RegistrationProblemCode.NoPlacesLeft, Assert.Single(result.Problems).Code);
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(Jdoe, id));
        Assert.Contains(F.Emails.Sent, m => m.Type == EmailTypes.WaitingListPromoted && m.To.Address == "jdoe@example.org");
    }

    [Fact]
    public async Task Promoted_users_of_a_moved_event_get_only_the_promotion_email()
    {
        await InitAsync();
        var id = await FullAsync();
        await JoinAsync(Jdoe, id);
        F.Emails.Sent.Clear();

        Assert.True((await ChangeAsync(id, Input(places: 2) with { Start = At(Tuesday, "14:00"), End = At(Tuesday, "16:00") })).Succeeded);

        Assert.Equal(["anna@example.org"], F.Emails.Sent.Where(m => m.Type == EmailTypes.EventMoved).Select(m => m.To.Address));
        Assert.Single(F.Emails.Sent, m => m.Type == EmailTypes.WaitingListPromoted && m.To.Address == "jdoe@example.org");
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
        Assert.Equal(1, await PositionAsync(Jdoe, id));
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

        Assert.Equal(1, (await _events.GetAsync(Admin, id))!.Registered);
    }
}
