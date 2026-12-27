using Slotter.Time;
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

/// <summary>Minimum number of participants: saving (<see cref="EventService.SaveAsync"/>) and the automatic cancellation.</summary>
public sealed class EventServiceMinimumTests : BookingTestBase
{
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;

    public EventServiceMinimumTests()
    {
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private static DateTime Friday => Monday.AddDays(4);

    private static DateTime Wednesday => Monday.AddDays(2);

    private static readonly EventLead TwoDays = new(2, TimeUnit.Days);

    private static readonly IReadOnlyDictionary<string, string?> NoAnswers = new Dictionary<string, string?>();

    /// <summary>"3D printing workshop" Friday 14:00–17:00, deadline Wednesday 14:00 by default.</summary>
    private EventInput Input(int? minimum = 4, EventLead? lead = null, int? places = 10, bool registration = true, IReadOnlyList<EventResourceInput>? resources = null) =>
        new("3D printing workshop", null, At(Friday, "14:00"), At(Friday, "17:00"), places, null, Assistant.Id, resources ?? [],
            new EventRegistrationInput(registration, MinimumParticipants: minimum, MinimumLead: minimum is null ? null : lead ?? TwoDays));

    private async Task<int> CreateAsync(EventInput input)
    {
        var result = await _events.SaveAsync(Admin, null, null, input, null);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Field}")));
        return result.Id!.Value;
    }

    private async Task<EventResult> ChangeAsync(int id, EventInput input) =>
        await _events.SaveAsync(Admin, id, (await _events.GetAsync(Admin, id))!.ChangedAt, input, null);

    private async Task RegisterAsync(int id, params ApplicationUser[] users)
    {
        foreach (var user in users)
        {
            var result = await _registrations.RegisterAsync(P(user), id, NoAnswers, true);
            Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        }
    }

    private async Task<ApplicationUser[]> UsersAsync(int count)
    {
        var users = new ApplicationUser[count];
        for (var i = 0; i < count; i++)
        {
            users[i] = await F.CreateUserAsync($"participant{i}", email: $"participant{i}@example.org");
        }

        return users;
    }

    private async Task<Event> EventAsync(int id)
    {
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Events.AsNoTracking().SingleAsync(e => e.Id == id);
    }

    [Fact]
    public async Task Save_stores_minimum_and_rejects_invalid_values()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));

        var id = await CreateAsync(Input());
        var ev = (await _events.GetAsync(Admin, id))!;
        Assert.Equal((4, TwoDays), (ev.MinimumParticipants, ev.MinimumLead));

        Problem(EventProblemCode.MinimumOutOfRange, EventFields.Minimum, await _events.SaveAsync(Admin, null, null, Input(minimum: 5, places: 5), null));
        Problem(EventProblemCode.DeadlineRequired, EventFields.MinimumLead,
            await _events.SaveAsync(Admin, null, null, Input() with { Registration = new EventRegistrationInput(true, MinimumParticipants: 4) }, null));
        Problem(EventProblemCode.MinimumWithoutRegistration, EventFields.Minimum,
            await _events.SaveAsync(Admin, null, null, Input(registration: false), null));
        Problem(EventProblemCode.MinimumOutOfRange, EventFields.Minimum, await ChangeAsync(id, Input(places: 4)));

        // Registration off removes nothing it does not own; without minimum the settings are cleared.
        Assert.True((await ChangeAsync(id, Input(minimum: null))).Succeeded);
        ev = (await _events.GetAsync(Admin, id))!;
        Assert.Equal((null, null), (ev.MinimumParticipants, ev.MinimumLead));
    }

    [Fact]
    public async Task Deadline_in_the_past_is_rejected_only_when_set_or_changed()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var id = await CreateAsync(Input());
        await RegisterAsync(id, await UsersAsync(4));

        F.Time.SetLocal(At(Wednesday, "15:00"));
        Problem(EventProblemCode.DeadlinePassed, EventFields.MinimumLead, await _events.SaveAsync(Admin, null, null, Input(), null));
        Problem(EventProblemCode.DeadlinePassed, EventFields.MinimumLead, await ChangeAsync(id, Input(minimum: 3)));
        Assert.True((await ChangeAsync(id, Input() with { Name = "3D printing basics" })).Succeeded);
        Assert.True((await ChangeAsync(id, Input(minimum: 3, lead: new EventLead(1, TimeUnit.Hours)))).Succeeded);
        Assert.True((await ChangeAsync(id, Input(minimum: null))).Succeeded);
    }

    [Fact]
    public async Task Too_few_participants_cancel_the_event_at_the_deadline()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var printer = await CreateResourceAsync("Prusa MK4");
        var id = await CreateAsync(Input(resources: [new EventResourceInput(printer, EventResourceMode.Use, null)]));
        var users = await UsersAsync(2);
        await RegisterAsync(id, [Jdoe, .. users]);
        await RegisterAsync(id, Anna);
        Assert.True((await _registrations.CancelOwnAsync(P(Anna), id)).Succeeded);
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Wednesday, "13:59"));
        Assert.Equal(0, await _events.CancelBelowMinimumAsync());
        F.Time.SetLocal(At(Wednesday, "14:00"));
        Assert.Equal(1, await _events.CancelBelowMinimumAsync());

        var ev = await EventAsync(id);
        Assert.Equal((EventStatus.Cancelled, true, null, null), (ev.Status, ev.CancelledAutomatically, ev.CancelledById, ev.CancellationReason));
        var summary = (await _events.GetAsync(Admin, id))!;
        Assert.Equal("Minimum number of participants not reached", summary.CancellationReason);
        var history = (await _events.GetHistoryAsync(Admin, id))!;
        Assert.Equal((EventChangeKind.AutoCancelled, null), (history[0].Kind, history[0].Actor));
        var log = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.EventCancelledAutomatically);
        Assert.Null(log.ActorUserId);

        var jdoe = Assert.Single(F.Emails.Sent, m => m.To.Address == "jdoe@example.org");
        Assert.Equal(EmailTypes.EventRegistrationEventCancelled, jdoe.Type);
        Assert.Contains("Minimum number of participants not reached", jdoe.TextBody);
        Assert.DoesNotContain(F.Emails.Sent, m => m.To.Address == "anna@example.org");
        var responsible = Assert.Single(F.Emails.Sent, m => m.To.Address == "assistant@example.org");
        Assert.Equal(EmailTypes.EventCancelled, responsible.Type);
        Assert.Contains("Cancelled automatically", responsible.TextBody);
        Assert.Contains("Minimum number of participants not reached", responsible.TextBody);

        var page = (await _registrations.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal(("Minimum number of participants not reached", "Minimum number of participants not reached"),
            (page.CancellationReason, page.Own!.CancellationReason));
        Assert.Equal("Minimum number of participants not reached", Assert.Single(await _registrations.GetMineAsync(P(Jdoe), true)).CancellationReason);
        await BookAsync(Jdoe, At(Friday, "14:00"), At(Friday, "15:00"), printer);

        // Anna cancelled before: her registration keeps no reason.
        Assert.Null((await _registrations.GetPageAsync(P(Anna), id))!.Own!.CancellationReason);
        Assert.Null(Assert.Single(await _registrations.GetMineAsync(P(Anna), true)).CancellationReason);
        var participants = (await _registrations.GetPageAsync(Admin, id))!.Participants;
        Assert.Null(participants.Single(p => p.User?.Id == Anna.Id).CancellationReason);
        Assert.Equal("Minimum number of participants not reached", participants.Single(p => p.User?.Id == Jdoe.Id).CancellationReason);

        // The event's booking names the automatic cancellation instead of a deleted user.
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            var bookingId = await db.Bookings.Where(b => b.EventId == id).Select(b => b.Id).SingleAsync();
            var details = (await Scope.ServiceProvider.GetRequiredService<BookingService>().GetAsync(Admin, bookingId))!;
            Assert.True(details.CancelledAutomatically);
            Assert.True(details.History[0] is { Kind: BookingChangeKind.Cancelled, Automatic: true });
            Assert.False(details.History[^1].Automatic);
        }

        // A second run sends nothing more.
        F.Emails.Sent.Clear();
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(0, await _events.CancelBelowMinimumAsync());
        Assert.Empty(F.Emails.Sent);
    }

    [Fact]
    public async Task A_failing_event_does_not_stop_the_others()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var failing = await CreateAsync(Input());
        await RegisterAsync(failing, Jdoe);
        var other = await CreateAsync(Input() with { Name = "Laser cutter workshop" });
        await RegisterAsync(other, Anna);
        F.Emails.OnSend = m => m.To.Address == "jdoe@example.org" ? throw new InvalidOperationException("SMTP down") : Task.CompletedTask;

        F.Time.SetLocal(At(Wednesday, "14:00"));
        Assert.Equal(1, await _events.CancelBelowMinimumAsync());

        Assert.Equal(EventStatus.Cancelled, (await EventAsync(other)).Status);
        Assert.Contains(F.Emails.Sent, m => m.To.Address == "anna@example.org");
    }

    [Fact]
    public async Task Reason_is_localized_for_each_recipient()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var id = await CreateAsync(Input());
        await PreferAsync(Jdoe, "de");
        await RegisterAsync(id, Jdoe);
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Wednesday, "14:00"));
        Assert.Equal(1, await _events.CancelBelowMinimumAsync());

        Assert.Contains("Mindestanzahl an Teilnehmenden nicht erreicht", Assert.Single(F.Emails.Sent, m => m.To.Address == "jdoe@example.org").TextBody);
        var de = await InCultureAsync("de", async () => (await _events.GetAsync(Admin, id))!.CancellationReason);
        Assert.Equal("Mindestanzahl an Teilnehmenden nicht erreicht", de);
    }

    [Fact]
    public async Task Reached_minimum_is_checked_once()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var id = await CreateAsync(Input());
        var users = await UsersAsync(4);
        await RegisterAsync(id, users);

        F.Time.SetLocal(At(Wednesday, "14:00"));
        Assert.Equal(0, await _events.CancelBelowMinimumAsync());
        Assert.NotNull((await EventAsync(id)).MinimumCheckedAt);

        Assert.True((await _registrations.CancelOwnAsync(P(users[0]), id)).Succeeded);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(0, await _events.CancelBelowMinimumAsync());
        Assert.Equal(EventStatus.Scheduled, (await EventAsync(id)).Status);

        // A new deadline is checked again.
        Assert.True((await ChangeAsync(id, Input(lead: new EventLead(1, TimeUnit.Hours)))).Succeeded);
        Assert.Null((await EventAsync(id)).MinimumCheckedAt);
        F.Time.SetLocal(At(Friday, "13:00"));
        Assert.Equal(1, await _events.CancelBelowMinimumAsync());
    }

    [Fact]
    public async Task Started_events_and_events_without_minimum_are_not_cancelled()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var late = await CreateAsync(Input());
        var without = await CreateAsync(Input(minimum: null));

        F.Time.SetLocal(At(Friday, "14:00"));
        Assert.Equal(0, await _events.CancelBelowMinimumAsync());
        Assert.Equal(EventStatus.Scheduled, (await EventAsync(late)).Status);
        Assert.Equal(EventStatus.Scheduled, (await EventAsync(without)).Status);
    }

    [Fact]
    public async Task Event_page_shows_the_minimum_until_the_deadline()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var id = await CreateAsync(Input());
        await RegisterAsync(id, await UsersAsync(4));

        var page = (await _registrations.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((4, At(Wednesday, "14:00")), (page.MinimumParticipants, page.MinimumDeadline));

        F.Time.SetLocal(At(Wednesday, "14:00"));
        var after = (await _registrations.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((null, null), (after.MinimumParticipants, after.MinimumDeadline));
    }

    [Fact]
    public async Task Templates_carry_minimum_and_deadline()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "09:00"));
        var templates = Scope.ServiceProvider.GetRequiredService<EventTemplateService>();
        var input = new EventTemplateInput("3D printing workshop", null, 180, 10, null, [],
            new EventRegistrationInput(true, MinimumParticipants: 4, MinimumLead: TwoDays));

        var result = await templates.SaveAsync(Admin, null, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        var template = (await templates.GetAsync(Admin, result.Id!.Value))!;
        Assert.Equal((4, TwoDays), (template.MinimumParticipants, template.MinimumLead));
        var registration = template.NewEvent(At(Friday, "14:00"), Assistant.Id).Registration!;
        Assert.Equal((4, TwoDays), (registration.MinimumParticipants, registration.MinimumLead));

        Assert.Equal(EventProblemCode.MinimumOutOfRange,
            Assert.Single((await templates.SaveAsync(Admin, null, input with { Places = 4 })).Problems).Code);
    }

    private static void Problem(EventProblemCode code, string field, EventResult result)
    {
        var problem = Assert.Single(result.Problems);
        Assert.Equal((code, field), (problem.Code, problem.Field));
    }
}
