using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Email;
using Slotter.Configuration;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.History;
using Slotter.Resources;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Events;

public sealed class EventServiceTests : BookingTestBase
{
    private readonly EventService _service;

    public EventServiceTests() => _service = Scope.ServiceProvider.GetRequiredService<EventService>();

    private static DateTime Tuesday => Monday.AddDays(1);

    private static DateTime Wednesday => Monday.AddDays(2);

    private static EventResourceInput Use(int id, int? instances = null) => new(id, EventResourceMode.Use, instances);

    private static EventResourceInput Block(int id, int? instances = null) => new(id, EventResourceMode.Block, instances);

    private EventInput Input(string name, DateTime start, DateTime end, params EventResourceInput[] resources) =>
        new(name, null, start, end, null, null, Assistant.Id, resources);

    private async Task<int> CreateAsync(EventInput input, IReadOnlyDictionary<int, bool>? cancel = null)
    {
        var result = await _service.SaveAsync(Admin, null, null, input, cancel);
        Assert.True(result.Succeeded,
            string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}")) + string.Join(", ", result.Conflicts.Select(c => c.BookingId)));
        return result.Id!.Value;
    }

    private async Task<EventResult> ChangeAsync(int id, EventInput input, IReadOnlyDictionary<int, bool>? cancel = null) =>
        await _service.SaveAsync(Admin, id, (await _service.GetAsync(Admin, id))!.ChangedAt, input, cancel);

    private async Task<EventResult> CancelAsync(int id, string? reason) =>
        await _service.CancelAsync(Admin, id, (await _service.GetAsync(Admin, id))!.ChangedAt, reason);

    private async Task<List<Booking>> EventBookingsAsync(int id, bool includeCancelled = false)
    {
        await using var db = await DbAsync();
        return await db.Bookings.AsNoTracking()
            .Where(b => b.EventId == id && (includeCancelled || b.CancelledAt == null)).OrderBy(b => b.Id).ToListAsync();
    }

    private async Task<List<BlockedTime>> EventBlockedTimesAsync(int id)
    {
        await using var db = await DbAsync();
        return await db.BlockedTimes.AsNoTracking().Include(b => b.Resources).Where(b => b.EventId == id).ToListAsync();
    }

    private static string Id(ApplicationUser user) => user.Id;

    [Fact]
    public async Task Create_books_used_and_blocks_other_resources()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 3);
        F.Emails.Sent.Clear();

        var id = await CreateAsync(Input("Laser cutter introduction", At(Monday, "12:45"), At(Monday, "14:15"), Use(laser), Block(printer, 2)));

        var booking = Assert.Single(await EventBookingsAsync(id));
        Assert.Equal(((string?)null, At(Monday, "12:45"), At(Monday, "14:15"), 0m, false, laser),
            (booking.UserId, booking.Start, booking.End, booking.Total, booking.SendReminder, booking.ResourceId));
        var blocked = Assert.Single(await EventBlockedTimesAsync(id));
        Assert.Equal((printer, (int?)2, "Laser cutter introduction", At(Monday, "12:45"), (DateTime?)At(Monday, "14:15")),
            (Assert.Single(blocked.Resources).ResourceId, blocked.Resources[0].Instances, blocked.Reason, blocked.Start, blocked.End));
        var ev = (await _service.GetAsync(Admin, id))!;
        Assert.Equal(("assistant", "admin", EventStatus.Scheduled), (ev.Responsible!.UserName, ev.CreatedBy!.UserName, ev.Status));
        Assert.Equal(["3D printer", "Laser cutter"], ev.Resources.Select(r => r.Name));
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.EventAssigned, "assistant@example.org"), (mail.Type, mail.To.Address));
        Assert.Contains("Laser cutter introduction", mail.Subject);
        Assert.Contains("https://slotter.example.org/bookings", mail.TextBody);
        var entry = Assert.Single(await F.EventsAsync(), e => e.SubjectType == SubjectTypes.Event);
        Assert.Equal((EventTypes.Resources.EventCreated, "Laser cutter introduction"), (entry.Type, entry.SubjectName));
        Assert.DoesNotContain(await F.EventsAsync(), e => e.SubjectType is SubjectTypes.Booking or SubjectTypes.BlockedTime);
    }

    [Fact]
    public async Task Assignment_email_uses_the_language_of_the_responsible_user()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await PreferAsync(Assistant, "de");
        F.Emails.Sent.Clear();

        await InCultureAsync("en", () => CreateAsync(Input("Laser cutter introduction", At(Monday, "12:45"), At(Monday, "14:15"), Use(laser))));

        Assert.Equal("Du bist verantwortlich für die Veranstaltung Laser cutter introduction", Assert.Single(F.Emails.Sent).Subject);
    }

    [Fact]
    public async Task No_email_when_the_actor_is_responsible()
    {
        await InitAsync();
        F.Emails.Sent.Clear();

        await CreateAsync(Input("Workshop", At(Monday, "12:00"), At(Monday, "13:00")) with { ResponsibleUserId = AdminUser.Id });

        Assert.Empty(F.Emails.Sent);
    }

    [Theory]
    [InlineData("", "12:00", "13:00", null, null, EventProblemCode.NameRequired, EventFields.Name)]
    [InlineData("x", "13:00", "12:00", null, null, EventProblemCode.EndBeforeStart, EventFields.End)]
    [InlineData("x", "12:00", "13:00", 0, null, EventProblemCode.PlacesOutOfRange, EventFields.Places)]
    [InlineData("x", "12:00", "13:00", 1000, null, EventProblemCode.PlacesOutOfRange, EventFields.Places)]
    [InlineData("x", "12:00", "13:00", null, -1.0, EventProblemCode.FeeInvalid, EventFields.Fee)]
    [InlineData("x", "12:00", "13:00", null, 1.005, EventProblemCode.FeeInvalid, EventFields.Fee)]
    public async Task Validation(string name, string start, string end, int? places, double? fee, EventProblemCode code, string field)
    {
        await InitAsync();
        var input = new EventInput(name, null, At(Monday, start), At(Monday, end), places, (decimal?)fee, Assistant.Id, []);

        var result = await _service.SaveAsync(Admin, null, null, input, null);

        Assert.Equal(new EventProblem(code, field), Assert.Single(result.Problems));
        await using var db = await DbAsync();
        Assert.Empty(db.Events);
    }

    [Fact]
    public void Validation_of_resources_and_responsible()
    {
        var input = new EventInput(new string('x', Event.NameMaxLength + 1), new string('x', Event.DescriptionMaxLength + 1), Monday,
            Monday.AddHours(1), null, 12.5m, null, [Use(1), Use(1), Block(1), Use(2, 0)]);

        Assert.Equal(
            [EventProblemCode.NameTooLong, EventProblemCode.DescriptionTooLong, EventProblemCode.ResourceTwice,
                EventProblemCode.InstancesOutOfRange, EventProblemCode.ResponsibleRequired],
            EventService.Validate(input).Select(p => p.Code));
    }

    [Fact]
    public async Task Instances_at_most_those_of_the_resource()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 3);

        var result = await _service.SaveAsync(Admin, null, null, Input("x", At(Monday, "12:00"), At(Monday, "13:00"), Block(printer, 4)), null);

        Assert.Equal(new EventProblem(EventProblemCode.InstancesOutOfRange, EventFields.Resources, "3D printer"), Assert.Single(result.Problems));
    }

    [Fact]
    public async Task Member_is_blocked_but_not_used()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        var left = (await Resources.GetMembersAsync(printer))[0].Id;

        var used = await _service.SaveAsync(Admin, null, null, Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(left)), null);
        Assert.Equal(EventProblemCode.Resource, Assert.Single(used.Problems).Code);

        var blocked = await _service.SaveAsync(Admin, null, null, Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Block(left)), null);
        Assert.Empty(blocked.Problems);
    }

    [Fact]
    public async Task One_resource_used_and_blocked_in_parts()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 4);

        var id = await CreateAsync(Input("Workshop", At(Monday, "12:45"), At(Monday, "14:15"), Use(printer, 1), Block(printer, 1)));

        Assert.Equal(printer, Assert.Single(await EventBookingsAsync(id)).ResourceId);
        var blocked = Assert.Single(await EventBlockedTimesAsync(id));
        Assert.Equal((printer, (int?)1), (Assert.Single(blocked.Resources).ResourceId, blocked.Resources[0].Instances));

        // Dropping the blocked part keeps the booking and removes the block.
        Assert.True((await ChangeAsync(id, Input("Workshop", At(Monday, "12:45"), At(Monday, "14:15"), Use(printer, 2)))).Succeeded);
        Assert.Equal(2, (await EventBookingsAsync(id)).Count);
        Assert.Empty(await EventBlockedTimesAsync(id));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(null, 1)]
    public async Task Used_and_blocked_instances_at_most_those_of_the_resource(int? used, int blocked)
    {
        await InitAsync();
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 4);

        var result = await _service.SaveAsync(Admin, null, null,
            Input("x", At(Monday, "12:45"), At(Monday, "14:15"), Use(printer, used), Block(printer, blocked)), null);

        var problem = Assert.Single(result.Problems);
        Assert.Equal(new EventProblem(EventProblemCode.InstancesExceedResource, EventFields.Resources, "3D printer", Count: 4), problem);
        Assert.Equal("3D printer: used and blocked instances together exceed its 4 instances.",
            EventProblemText.Format(L, problem));
    }

    [Fact]
    public async Task Part_out_of_range_is_reported_once()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 4);

        var result = await _service.SaveAsync(Admin, null, null,
            Input("x", At(Monday, "12:45"), At(Monday, "14:15"), Use(printer, 5), Block(printer, 1)), null);

        Assert.Equal(EventProblemCode.InstancesOutOfRange, Assert.Single(result.Problems).Code);
    }

    [Fact]
    public async Task Used_and_blocked_parts_count_together_against_other_events()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 3);
        await CreateAsync(Input("Other", At(Monday, "12:45"), At(Monday, "14:15"), Block(printer, 1)));

        var result = await _service.SaveAsync(Admin, null, null,
            Input("x", At(Monday, "12:45"), At(Monday, "14:15"), Use(printer, 1), Block(printer, 2)), null);

        Assert.Equal(EventProblemCode.Resource, Assert.Single(result.Problems).Code);
        Assert.True((await _service.SaveAsync(Admin, null, null,
            Input("y", At(Monday, "12:45"), At(Monday, "14:15"), Use(printer, 1), Block(printer, 1)), null)).Succeeded);
    }

    [Fact]
    public async Task Responsible_must_be_active()
    {
        await InitAsync();
        await using (var db = await DbAsync())
        {
            await db.Users.Where(u => u.Id == Ben.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDeactivated, true));
        }

        var result = await _service.SaveAsync(Admin, null, null, Input("x", At(Monday, "12:00"), At(Monday, "13:00")) with { ResponsibleUserId = Ben.Id },
            null);

        Assert.Equal(EventProblemCode.ResponsibleNotFound, Assert.Single(result.Problems).Code);
    }

    [Fact]
    public async Task Start_in_the_past_only_for_new_events()
    {
        await InitAsync();
        var id = await CreateAsync(Input("Intro", At(Monday, "09:00"), At(Monday, "12:00")));

        var past = await _service.SaveAsync(Admin, null, null, Input("Old", At(Monday, "08:59"), At(Monday, "12:00")), null);
        Assert.Equal(new EventProblem(EventProblemCode.StartInPast, EventFields.Start), Assert.Single(past.Problems));

        F.Time.SetLocal(At(Monday, "10:00"));
        Assert.True((await ChangeAsync(id, Input("Intro", At(Monday, "09:00"), At(Monday, "12:00")) with { Places = 12 })).Succeeded);
    }

    [Fact]
    public async Task Start_and_end_of_a_stored_event_are_fixed()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:45"), At(Monday, "14:15"), Use(laser)));
        F.Time.Advance(TimeSpan.FromMinutes(1));

        var moved = await ChangeAsync(id, Input("Intro", At(Tuesday, "12:45"), At(Tuesday, "14:15"), Use(laser)));
        var longer = await ChangeAsync(id, Input("Intro", At(Monday, "12:45"), At(Monday, "15:00"), Use(laser)));
        F.Time.SetLocal(At(Monday, "13:00"));
        var running = await ChangeAsync(id, Input("Intro", At(Monday, "12:45"), At(Monday, "14:30"), Use(laser)));

        foreach (var result in new[] { moved, longer, running })
        {
            Assert.Equal(new EventProblem(EventProblemCode.PeriodFixed, EventFields.Start), Assert.Single(result.Problems));
        }

        Assert.Equal(At(Monday, "12:45"), Assert.Single(await EventBookingsAsync(id)).Start);
        Assert.Single(await _service.GetHistoryAsync(Admin, id) ?? []);
    }

    [Fact]
    public async Task Without_permission()
    {
        await InitAsync();

        var result = await _service.SaveAsync(P(Assistant), null, null, Input("x", At(Monday, "12:00"), At(Monday, "13:00")), null);

        Assert.Equal(EventProblemCode.NotAllowed, Assert.Single(result.Problems).Code);
        Assert.Null(await _service.GetAllAsync(P(Assistant), new EventListFilter()));
    }

    [Fact]
    public async Task Without_permission_every_operation_is_refused()
    {
        await InitAsync();
        var id = await CreateAsync(Input("x", At(Monday, "12:00"), At(Monday, "13:00")));
        var changedAt = (await _service.GetAsync(Admin, id))!.ChangedAt;
        var member = P(Assistant);

        Assert.Null(await _service.GetAsync(member, id));
        Assert.Equal(EventProblemCode.NotAllowed, Assert.Single((await _service.CancelAsync(member, id, changedAt, "r")).Problems).Code);
        Assert.Equal(EventProblemCode.NotAllowed, Assert.Single((await _service.DeleteAsync(member, id)).Problems).Code);
        Assert.Empty(await _service.GetRoleChoicesAsync(member));
        Assert.Null(await _service.GetPersonAsync(member, Assistant.Id));
        Assert.Empty(await _service.SearchUsersAsync(member, "sam"));
    }

    [Fact]
    public async Task Unknown_event_or_resource()
    {
        await InitAsync();
        var input = Input("x", At(Monday, "12:00"), At(Monday, "13:00"));

        Assert.Equal(EventProblemCode.NotFound, Assert.Single((await _service.SaveAsync(Admin, 999, Monday, input, null)).Problems).Code);
        Assert.Equal(EventProblemCode.NotFound, Assert.Single((await _service.CancelAsync(Admin, 999, Monday, "r")).Problems).Code);
        Assert.Equal(EventProblemCode.NotFound, Assert.Single((await _service.DeleteAsync(Admin, 999)).Problems).Code);
        Assert.Equal(EventProblemCode.ResourceNotFound,
            Assert.Single((await _service.SaveAsync(Admin, null, null, input with { Resources = [Use(999)] }, null)).Problems).Code);
        Assert.Equal(EventProblemCode.ResourceNotFound,
            Assert.Single((await _service.SaveAsync(Admin, null, null, input with { Resources = [Block(999)] }, null)).Problems).Code);
    }

    [Fact]
    public async Task Cancel_checks_the_version()
    {
        await InitAsync();
        var id = await CreateAsync(Input("x", At(Monday, "12:00"), At(Monday, "13:00")));
        var stale = (await _service.GetAsync(Admin, id))!.ChangedAt;
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await ChangeAsync(id, Input("y", At(Monday, "12:00"), At(Monday, "13:00")))).Succeeded);

        Assert.Equal(EventProblemCode.ChangedMeanwhile, Assert.Single((await _service.CancelAsync(Admin, id, stale, "r")).Problems).Code);
    }

    [Fact]
    public async Task Responsible_user_lookup_and_role_choices()
    {
        await InitAsync();

        Assert.Equal("assistant", (await _service.GetPersonAsync(Admin, Assistant.Id))!.UserName);
        Assert.Null(await _service.GetPersonAsync(Admin, "missing"));
        Assert.Contains(await _service.SearchUsersAsync(Admin, "assist"), p => p.Id == Assistant.Id);
        Assert.Empty(await _service.SearchUsersAsync(Admin, " "));
        var choices = await _service.GetRoleChoicesAsync(Admin);
        Assert.Contains(choices, c => c.Id == MemberRole);
        Assert.DoesNotContain(choices, c => c.Name == Roles.Administrator);
        // Offered for registration access, but not as completion role.
        Assert.Contains(choices, c => c.Id == BuiltInRoles.SignedInUsersId && !c.CanPassOn);
    }

    [Fact]
    public void Question_label_too_long() =>
        Assert.Equal([EventProblemCode.QuestionLabelTooLong], EventService.ValidateRegistration(new(true, Questions:
            [new EventQuestionInput(new string('x', EventQuestion.LabelMaxLength + 1), BookingAttributeType.Checkbox, false)])).Select(p => p.Code));

    [Fact]
    public async Task Used_resource_outside_the_responsible_users_opening_hours()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");

        var result = await _service.SaveAsync(Admin, null, null, Input("x", At(Monday, "09:45"), At(Monday, "11:15"), Use(laser)), null);

        var problem = Assert.Single(result.Problems);
        Assert.Equal((EventProblemCode.Resource, BookingViolation.OutsideOpeningHours), (problem.Code, problem.Detail!.Issue!.Violation));
        Assert.Equal("Laser cutter: The booking lies outside the opening hours.", EventProblemText.Format(L, problem));
    }

    [Fact]
    public async Task Blocked_resource_ignores_opening_hours_and_access()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.OwnAccessRoles.Add(new ResourceRole { RoleId = MemberRole });
        });

        var id = await CreateAsync(Input("x", At(Monday, "09:45"), At(Monday, "11:15"), Block(laser)));

        Assert.Single(await EventBlockedTimesAsync(id));
    }

    [Fact]
    public async Task Used_resource_without_access()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.OwnAccessRoles.Add(new ResourceRole { RoleId = MemberRole });
        });

        var result = await _service.SaveAsync(Admin, null, null, Input("x", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)), null);

        Assert.Equal(BookingViolation.NoAccess, Assert.Single(result.Problems).Detail!.Issue!.Violation);
    }

    [Fact]
    public async Task Odd_times_inside_opening_hours()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.MinDurationMinutes = 120);

        var id = await CreateAsync(Input("x", At(Monday, "12:45"), At(Monday, "13:17"), Use(laser)));

        Assert.Single(await EventBookingsAsync(id));
    }

    [Fact]
    public async Task Blocked_time_makes_resource_unavailable()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var blocked = Scope.ServiceProvider.GetRequiredService<BlockedTimeService>();
        Assert.True((await blocked.SaveAsync(Admin, null, null,
            new BlockedTimeInput([laser], At(Monday, "13:00"), At(Monday, "14:00"), null, "Maintenance"))).Succeeded);

        var result = await _service.SaveAsync(Admin, null, null, Input("x", At(Monday, "12:00"), At(Monday, "15:00"), Use(laser)), null);

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.Blocked, "Maintenance"), (problem.Detail!.Code, problem.Detail.Reason));
    }

    [Fact]
    public async Task Other_event_makes_resource_unavailable_but_not_ordinary_bookings()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 2);
        await CreateAsync(Input("First", At(Monday, "12:00"), At(Monday, "14:00"), Use(laser), Block(printer, 1)));
        await BookAsync(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), laser);

        var result = await _service.SaveAsync(Admin, null, null, Input("Second", At(Monday, "13:00"), At(Monday, "17:00"), Block(laser), Block(printer, 1)), null);

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.UsedByEvent, "First", "Laser cutter"), (problem.Detail!.Code, problem.Detail.Reason, problem.Resource));
        Assert.Empty(result.Conflicts);
    }

    [Fact]
    public async Task Conflicting_bookings_are_kept_or_cancelled()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var kept = await BookAsync(Jdoe, At(Monday, "12:00"), At(Monday, "13:00"), laser);
        var cancelled = await BookAsync(Anna, At(Monday, "14:00"), At(Monday, "15:00"), laser);
        var input = Input("Workshop", At(Monday, "12:30"), At(Monday, "16:00"), Use(laser));

        var first = await _service.SaveAsync(Admin, null, null, input, null);
        Assert.Equal([kept, cancelled], first.Conflicts.Select(c => c.BookingId));
        await using (var db = await DbAsync())
        {
            Assert.Empty(db.Events);
        }

        F.Emails.Sent.Clear();
        var id = await CreateAsync(input, new Dictionary<int, bool> { [kept] = false, [cancelled] = true });

        Assert.False((await LoadAsync(kept))!.IsCancelled);
        Assert.True((await LoadAsync(cancelled))!.IsCancelled);
        Assert.Contains(F.Emails.Sent, m => m.Type == EmailTypes.BookingCancelled && m.To.Address == "anna@example.org" && m.TextBody.Contains("Workshop"));

        // Kept bookings are not listed again.
        var changed = await ChangeAsync(id, input with { Name = "Workshop 2" });
        Assert.True(changed.Succeeded);
    }

    [Fact]
    public async Task Ordinary_booking_rejected_while_event_uses_the_resource()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await CreateAsync(Input("Workshop", At(Monday, "12:00"), At(Monday, "14:00"), Use(laser)));

        var result = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "13:30"), laser));

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.UsedByEvent, "Workshop"), (problem.Code, problem.Reason));
        Assert.StartsWith("Laser cutter is used by the event \"Workshop\"", BookingProblemText.Format(L, problem));
    }

    [Fact]
    public async Task Change_keeps_bookings_and_blocked_times_without_user()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:45"), At(Monday, "14:15"), Use(laser), Block(printer)));
        var bookingId = Assert.Single(await EventBookingsAsync(id)).Id;
        F.Emails.Sent.Clear();

        var result = await ChangeAsync(id, Input("Intro", At(Monday, "12:45"), At(Monday, "14:15"), Use(laser), Block(printer)) with
        {
            ResponsibleUserId = Jdoe.Id,
        });

        Assert.True(result.Succeeded);
        var booking = Assert.Single(await EventBookingsAsync(id));
        Assert.Equal((bookingId, (string?)null, At(Monday, "12:45"), At(Monday, "14:15")), (booking.Id, booking.UserId, booking.Start, booking.End));
        Assert.Equal(At(Monday, "12:45"), Assert.Single(await EventBlockedTimesAsync(id)).Start);
        Assert.Equal((EmailTypes.EventAssigned, "jdoe@example.org"), (Assert.Single(F.Emails.Sent).Type, F.Emails.Sent[0].To.Address));
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.EventChanged);
        // The log names the field only; the history resolves the user ids.
        Assert.Contains("Responsible", entry.Details[EventDetailKeys.Changes]);
        Assert.DoesNotContain("jdoe", entry.Details[EventDetailKeys.Changes]);
        var responsible = (await _service.GetHistoryAsync(Admin, id))![0].Fields.Single(f => f.Field == EventHistory.Responsible);
        Assert.Equal(["assistant"], responsible.Before);
        Assert.Equal(["jdoe"], responsible.After);
    }

    [Fact]
    public async Task Change_of_modes_and_instances()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 3);
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateAsync(Input("x", At(Monday, "12:00"), At(Monday, "13:00"), Use(printer, 2), Block(laser)));
        Assert.Equal(2, (await EventBookingsAsync(id)).Count);

        Assert.True((await ChangeAsync(id, Input("x", At(Monday, "12:00"), At(Monday, "13:00"), Use(printer), Use(laser)))).Succeeded);
        Assert.Equal(4, (await EventBookingsAsync(id)).Count);
        Assert.Empty(await EventBlockedTimesAsync(id));

        Assert.True((await ChangeAsync(id, Input("x", At(Monday, "12:00"), At(Monday, "13:00"), Block(printer, 1)))).Succeeded);
        Assert.Empty(await EventBookingsAsync(id));
        Assert.Equal(4, (await EventBookingsAsync(id, includeCancelled: true)).Count);
        Assert.Equal((int?)1, Assert.Single(Assert.Single(await EventBlockedTimesAsync(id)).Resources).Instances);
    }

    [Fact]
    public async Task Change_checks_version_and_end()
    {
        await InitAsync();
        var id = await CreateAsync(Input("x", At(Monday, "12:00"), At(Monday, "13:00")));
        var stale = (await _service.GetAsync(Admin, id))!.ChangedAt;
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await ChangeAsync(id, Input("y", At(Monday, "12:00"), At(Monday, "13:00")))).Succeeded);

        Assert.Equal(EventProblemCode.ChangedMeanwhile,
            Assert.Single((await _service.SaveAsync(Admin, id, stale, Input("z", At(Monday, "12:00"), At(Monday, "13:00")), null)).Problems).Code);

        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(EventProblemCode.Ended, Assert.Single((await ChangeAsync(id, Input("z", At(Monday, "12:00"), At(Monday, "13:00")))).Problems).Code);
        Assert.Equal(EventProblemCode.Ended, Assert.Single((await CancelAsync(id, "r")).Problems).Code);
    }

    [Fact]
    public async Task Responsible_user_opens_event_bookings_others_get_not_found()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)) with { ResponsibleUserId = Jdoe.Id });
        var bookingId = Assert.Single(await EventBookingsAsync(id)).Id;

        var details = await Bookings.GetAsync(P(Jdoe), bookingId);

        Assert.Equal(((BookingPerson?)null, "Intro"), (details!.User, details.Event!.Name));
        Assert.Null(await Bookings.GetAsync(P(Anna), bookingId));
        Assert.Empty(await Bookings.GetMineAsync(P(Jdoe), false));
        Assert.Equal([bookingId], (await Bookings.GetEventBookingsAsync(P(Jdoe), id)).Select(b => b.Id));
        Assert.Equal([bookingId], (await Bookings.GetEventBookingsAsync(Admin, id)).Select(b => b.Id));
        Assert.Empty(await Bookings.GetEventBookingsAsync(P(Anna), id));

        Assert.True((await ChangeAsync(id, Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)) with { ResponsibleUserId = Anna.Id })).Succeeded);

        Assert.Null(await Bookings.GetAsync(P(Jdoe), bookingId));
        Assert.NotNull(await Bookings.GetAsync(P(Anna), bookingId));
        Assert.Empty(await Bookings.GetEventBookingsAsync(P(Jdoe), id));
    }

    [Fact]
    public async Task Event_bookings_and_blocked_times_change_only_through_the_event()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser), Block(printer)));
        var bookingId = Assert.Single(await EventBookingsAsync(id)).Id;
        var blockedId = Assert.Single(await EventBlockedTimesAsync(id)).Id;

        Assert.Equal(BookingProblemCode.BelongsToEvent, Assert.Single((await Bookings.CancelAsync(P(Assistant), bookingId)).Problems).Code);
        Assert.Equal(BookingProblemCode.BelongsToEvent, Assert.Single((await Bookings.CancelAsync(Admin, bookingId)).Problems).Code);
        var details = (await Bookings.GetAsync(Admin, bookingId))!;
        Assert.Equal((false, "Intro"), (details.CanChange, details.Event!.Name));
        Assert.Empty(await Bookings.GetMineAsync(P(Assistant), false));
        Assert.Equal("Intro", (await Bookings.GetAsync(P(Assistant), bookingId))!.Event!.Name);

        var blocked = Scope.ServiceProvider.GetRequiredService<BlockedTimeService>();
        Assert.Null(await blocked.GetAsync(Admin, blockedId));
        Assert.Equal("Intro", Assert.Single((await blocked.GetAllAsync(Admin, new BlockedTimeFilter()))!).Event!.Name);
        Assert.Equal(BlockedTimeProblemCode.BelongsToEvent, Assert.Single((await blocked.DeleteAsync(Admin, blockedId)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.BelongsToEvent, Assert.Single((await blocked.SaveAsync(Admin, blockedId, null,
            new BlockedTimeInput([printer], At(Monday, "12:00"), At(Monday, "13:00"), null, "x"))).Problems).Code);
        Assert.Equal([], await blocked.GetConflictsAsync(Admin, blockedId));
        Assert.Equal(BlockedTimeProblemCode.BelongsToEvent, Assert.Single((await blocked.CancelConflictingAsync(Admin, blockedId, bookingId)).Problems).Code);
        F.Time.SetLocal(At(Monday, "12:30"));
        Assert.Equal(BlockedTimeProblemCode.BelongsToEvent, Assert.Single((await blocked.EndNowAsync(Admin, blockedId)).Problems).Code);
    }

    [Fact]
    public async Task Cancel_frees_resources()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser), Block(printer)));
        F.Emails.Sent.Clear();

        Assert.Equal(EventProblemCode.ReasonRequired, Assert.Single((await CancelAsync(id, " ")).Problems).Code);
        Assert.Equal(EventProblemCode.ReasonTooLong, Assert.Single((await CancelAsync(id,
            new string('x', Event.CancellationReasonMaxLength + 1))).Problems).Code);
        Assert.True((await CancelAsync(id, " Trainer is ill ")).Succeeded);

        var ev = (await _service.GetAsync(Admin, id))!;
        Assert.Equal((EventStatus.Cancelled, "Trainer is ill", false), (ev.Status, ev.CancellationReason, ev.IsChangeable));
        Assert.Empty(await EventBookingsAsync(id));
        Assert.Empty(await EventBlockedTimesAsync(id));
        Assert.Equal((EmailTypes.EventCancelled, "assistant@example.org"), (Assert.Single(F.Emails.Sent).Type, F.Emails.Sent[0].To.Address));
        Assert.Contains("Trainer is ill", F.Emails.Sent[0].TextBody);
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.EventCancelled);
        Assert.Equal("Trainer is ill", entry.Details[EventDetailKeys.CancellationReason]);
        Assert.DoesNotContain(await F.EventsAsync(), e => e.SubjectType is SubjectTypes.Booking or SubjectTypes.BlockedTime);
        Assert.Equal(EventProblemCode.Cancelled, Assert.Single((await CancelAsync(id, "again")).Problems).Code);
        Assert.Equal(EventProblemCode.Cancelled, Assert.Single((await ChangeAsync(id, Input("x", At(Monday, "12:00"), At(Monday, "13:00")))).Problems).Code);
        await BookAsync(Jdoe, At(Monday, "12:00"), At(Monday, "13:00"), laser);
        await BookAsync(Jdoe, At(Monday, "12:00"), At(Monday, "13:00"), printer);
    }

    [Fact]
    public async Task Delete_only_cancelled_or_ended()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)));
        var other = await CreateAsync(Input("Other", At(Tuesday, "12:00"), At(Tuesday, "13:00")));

        Assert.Equal(EventProblemCode.CancelFirst, Assert.Single((await _service.DeleteAsync(Admin, id)).Problems).Code);
        Assert.True((await CancelAsync(id, "r")).Succeeded);
        Assert.True((await _service.DeleteAsync(Admin, id)).Succeeded);
        F.Time.SetLocal(At(Tuesday, "13:00"));
        Assert.True((await _service.DeleteAsync(Admin, other)).Succeeded);

        Assert.Null(await _service.GetAsync(Admin, id));
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Resources.EventDeleted));
    }

    [Fact]
    public async Task List_filters()
    {
        await InitAsync();
        var past = await CreateAsync(Input("Past", At(Monday, "09:00"), At(Monday, "10:00")));
        var running = await CreateAsync(Input("Running", At(Monday, "10:00"), At(Monday, "12:00")));
        var later = await CreateAsync(Input("Later", At(Tuesday, "12:00"), At(Tuesday, "13:00")));
        var cancelled = await CreateAsync(Input("Cancelled", At(Wednesday, "12:00"), At(Wednesday, "13:00")));
        Assert.True((await CancelAsync(cancelled, "r")).Succeeded);
        F.Time.SetLocal(At(Monday, "11:00"));
        var monday = DateOnly.FromDateTime(Monday);
        var tuesday = monday.AddDays(1);

        Assert.Equal([past, running, later], (await _service.GetAllAsync(Admin, new EventListFilter()))!.Select(e => e.Id));
        Assert.True((await _service.GetAsync(Admin, running))!.IsRunning);
        Assert.Equal([later, cancelled], (await _service.GetAllAsync(Admin, new EventListFilter(tuesday, null, ShowCancelled: true)))!.Select(e => e.Id));
        Assert.Equal([past, running], (await _service.GetAllAsync(Admin, new EventListFilter(null, monday)))!.Select(e => e.Id));
        Assert.Equal([later], (await _service.GetAllAsync(Admin, new EventListFilter(tuesday, tuesday)))!.Select(e => e.Id));
    }

    [Fact]
    public async Task List_includes_event_started_before_the_range()
    {
        await InitAsync();
        var multiDay = await CreateAsync(Input("Multi-day", At(Monday, "12:00"), At(Wednesday, "10:00")));
        var tuesday = DateOnly.FromDateTime(Tuesday);

        Assert.Equal([multiDay], (await _service.GetAllAsync(Admin, new EventListFilter(tuesday, tuesday)))!.Select(e => e.Id));
        Assert.Empty((await _service.GetAllAsync(Admin, new EventListFilter(tuesday.AddDays(2), null)))!);
    }

    [Fact]
    public async Task Deleting_a_resource_removes_it_from_events()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser), Block(printer)));
        F.Emails.Sent.Clear();

        var version = (await _service.GetAsync(Admin, id))!.ChangedAt;
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await _service.DeleteResourceAsync(Admin, laser)).Succeeded);
        Assert.True((await _service.DeleteResourceAsync(Admin, printer)).Succeeded);

        var ev = (await _service.GetAsync(Admin, id))!;
        Assert.Empty(ev.Resources);
        Assert.NotEqual(version, ev.ChangedAt);
        Assert.Empty(await EventBookingsAsync(id, includeCancelled: true));
        Assert.Empty(await EventBlockedTimesAsync(id));
        Assert.Empty(F.Emails.Sent);
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Resources.EventChanged));
        Assert.DoesNotContain(await F.EventsAsync(), e => e.SubjectType == SubjectTypes.BlockedTime || e.Type == EventTypes.Bookings.Cancelled);
    }

    [Fact]
    public async Task Deleting_the_responsible_account_keeps_events_and_bookings()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var own = await BookAsync(Ben, At(Tuesday, "12:00"), At(Tuesday, "13:00"), laser);
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)) with { ResponsibleUserId = Ben.Id });

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, true)).Succeeded);

        Assert.Null(await LoadAsync(own));
        var booking = Assert.Single(await EventBookingsAsync(id));
        Assert.Null(booking.UserId);
        Assert.Null((await _service.GetAsync(Admin, id))!.Responsible);
    }

    [Fact]
    public async Task History_records_create_change_and_cancel()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer", r => r.Instances = 3);
        var organizers = (await F.Roles(Scope).SaveAsync(Admin, null, "Organizers", [Permissions.ManageEvents])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, organizers, Assistant.Id)).Succeeded);
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser), Block(printer, 2)));
        var unchanged = Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser), Block(printer, 2));

        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await ChangeAsync(id, unchanged)).Succeeded);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await _service.SaveAsync(P(Assistant), id, (await _service.GetAsync(Admin, id))!.ChangedAt,
            unchanged with { Places = 5, Description = "Bring\nglasses",
                ResponsibleUserId = Ben.Id, Resources = [Use(laser), Block(printer)] }, null)).Succeeded);
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await CancelAsync(id, "Trainer ill")).Succeeded);

        var history = (await _service.GetHistoryAsync(Admin, id))!;
        Assert.Equal([EventChangeKind.Cancelled, EventChangeKind.Changed, EventChangeKind.Created], history.Select(h => h.Kind));
        Assert.Equal(["admin", "assistant", "admin"], history.Select(h => h.Actor!.UserName));
        Assert.Equal(new EventFieldChange(EventHistory.Reason, [], ["Trainer ill"]), Assert.Single(history[0].Fields), new FieldComparer());
        Assert.Empty(history[2].Fields);
        var fields = history[1].Fields.ToDictionary(f => f.Field);
        Assert.Equal([EventHistory.Places, EventHistory.Responsible, EventHistory.Resources, EventHistory.Description],
            history[1].Fields.Select(f => f.Field));
        Assert.Equal((string[])[], fields[EventHistory.Places].Before);
        Assert.Equal(["5"], fields[EventHistory.Places].After);
        Assert.Equal(["assistant"], fields[EventHistory.Responsible].Before);
        Assert.Equal(["ben"], fields[EventHistory.Responsible].After);
        Assert.Equal(["block:2:3D printer", "use:all:Laser cutter"], fields[EventHistory.Resources].Before);
        Assert.Equal(["block:all:3D printer", "use:all:Laser cutter"], fields[EventHistory.Resources].After);
        Assert.Equal(["Bring", "glasses"], fields[EventHistory.Description].After);
    }

    [Fact]
    public async Task History_records_resource_deletion_and_keeps_entries_of_deleted_actors()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var organizers = (await F.Roles(Scope).SaveAsync(Admin, null, "Organizers", [Permissions.ManageEvents])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, organizers, Ben.Id)).Succeeded);
        var id = (await _service.SaveAsync(P(Ben), null, null, Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser), Block(printer)), null)).Id!.Value;

        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await _service.DeleteResourceAsync(Admin, printer)).Succeeded);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, true)).Succeeded);

        var history = (await _service.GetHistoryAsync(Admin, id))!;
        Assert.Equal([EventChangeKind.Changed, EventChangeKind.Created], history.Select(h => h.Kind));
        Assert.Equal("admin", history[0].Actor!.UserName);
        Assert.Null(history[1].Actor);
        var field = Assert.Single(history[0].Fields);
        Assert.Equal(EventHistory.Resources, field.Field);
        Assert.Equal(["block:all:3D printer", "use:all:Laser cutter"], field.Before);
        Assert.Equal(["use:all:Laser cutter"], field.After);
    }

    [Fact]
    public async Task History_and_log_keep_no_name_of_a_deleted_responsible_user()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)) with { ResponsibleUserId = Ben.Id });
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await ChangeAsync(id, Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)) with
        {
            ResponsibleUserId = Jdoe.Id,
        })).Succeeded);
        await using (var db = await DbAsync())
        {
            // An entry written before ids were stored holds the name, in another casing.
            db.EventChanges.Add(new EventChange
            {
                EventId = id, At = F.Time.GetUtcNow().UtcDateTime, Kind = EventChangeKind.Changed,
                Fields = [new EventFieldChange(EventHistory.Responsible, ["BEN"], ["jdoe"])],
            });
            db.EventLogEntries.Add(new EventLogEntry
            {
                OccurredAt = F.Time.GetUtcNow().UtcDateTime, Level = EventLevel.Information, Category = EventCategory.Resources,
                Type = EventTypes.Resources.EventChanged,
                Details = new() { [EventDetailKeys.Changes] = "Places: – → 5; Responsible: Ben → jdoe" },
            });
            await db.SaveChangesAsync();
        }

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, false)).Succeeded);

        var history = (await _service.GetHistoryAsync(Admin, id))!;
        Assert.All(history.SelectMany(h => h.Fields).Where(f => f.Field == EventHistory.Responsible),
            f => Assert.Equal("|jdoe", string.Join(",", f.Before) + "|" + string.Join(",", f.After)));
        await using var check = await DbAsync();
        Assert.DoesNotContain((await check.EventChanges.ToListAsync()).SelectMany(c => c.Fields),
            f => f.Before.Concat(f.After).Any(l => l.Equals("ben", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains(await check.EventLogEntries.ToListAsync(),
            e => e.Details.GetValueOrDefault(EventDetailKeys.Changes) == "Places: – → 5; Responsible");
    }

    [Fact]
    public async Task History_requires_permission_and_goes_with_the_event()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await CreateAsync(Input("Intro", At(Monday, "12:00"), At(Monday, "13:00"), Use(laser)));

        Assert.Null(await _service.GetHistoryAsync(P(Jdoe), id));
        Assert.True((await CancelAsync(id, "r")).Succeeded);
        Assert.True((await _service.DeleteAsync(Admin, id)).Succeeded);

        Assert.Null(await _service.GetHistoryAsync(Admin, id));
        await using var db = await DbAsync();
        Assert.False(await db.EventChanges.AnyAsync());
    }

    [Theory]
    [InlineData("use:all:Laser cutter", EventResourceMode.Use, null, "Laser cutter")]
    [InlineData("block:2:Room: A", EventResourceMode.Block, 2, "Room: A")]
    public void Resource_lines_round_trip(string line, EventResourceMode mode, int? instances, string name) =>
        Assert.Equal((mode, instances, name), EventHistory.ParseResourceLine(line));

    [Theory]
    [InlineData("other:1:x")]
    [InlineData("use:x:y")]
    [InlineData("use")]
    public void Invalid_resource_lines(string line) => Assert.Null(EventHistory.ParseResourceLine(line));

    [Fact]
    public void Display_formats_stored_lines()
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
            Assert.Equal(["Nutzt: Laser cutter", "Blockiert: 3D printer (2 Instanzen)", "odd"],
                EventHistory.Display(EventHistory.Resources, ["use:all:Laser cutter", "block:2:3D printer", "odd"], L, "EUR"));
            Assert.Equal([CurrencyFormat.Format(15m, "EUR")], EventHistory.Display(EventHistory.Fee, ["15.00"], L, "EUR"));
            Assert.Equal([BookingFormat.Interval(At(Monday, "09:45"), At(Monday, "11:15"))],
                EventHistory.Display(EventHistory.Interval, FieldHistory.Interval(At(Monday, "09:45"), At(Monday, "11:15")), L, "EUR"));
            Assert.Equal(["2026-x"], EventHistory.Display(EventHistory.Interval, ["2026-x"], L, "EUR"));
            Assert.Equal(["a", "b"], EventHistory.Display(EventHistory.Description, ["a", "b"], L, "EUR"));
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    [Fact]
    public void Log_changes_from_history_fields() =>
        Assert.Equal(
            [
                "Interval: 2027-01-04 09:00–10:00 → 2027-01-04 09:45–11:15",
                "Places: – → 5",
                "Resources: Laser cutter (uses all), Printer (blocks 2) → Laser cutter (uses all)",
                "Description",
            ],
            EventHistory.LogChanges(
            [
                new(EventHistory.Interval, FieldHistory.Interval(new(2027, 1, 4, 9, 0, 0), new(2027, 1, 4, 10, 0, 0)),
                    FieldHistory.Interval(new(2027, 1, 4, 9, 45, 0), new(2027, 1, 4, 11, 15, 0))),
                new(EventHistory.Places, [], ["5"]),
                new(EventHistory.Resources, ["use:all:Laser cutter", "block:2:Printer"], ["use:all:Laser cutter"]),
                new(EventHistory.Description, ["a"], ["b"]),
            ]));

    private sealed class FieldComparer : IEqualityComparer<EventFieldChange>
    {
        public bool Equals(EventFieldChange? x, EventFieldChange? y) =>
            x!.Field == y!.Field && x.Before.SequenceEqual(y.Before) && x.After.SequenceEqual(y.After);

        public int GetHashCode(EventFieldChange obj) => obj.Field.GetHashCode();
    }

    private IStringLocalizer<AppStrings> L => Scope.ServiceProvider.GetRequiredService<IStringLocalizer<AppStrings>>();

    private async Task<ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
}
