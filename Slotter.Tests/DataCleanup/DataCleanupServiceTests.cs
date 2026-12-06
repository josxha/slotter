using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.DataCleanup;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.DataCleanup;

/// <summary>Data is created in January 2027; the cleanup runs two years later with the default cutoff (one year before).</summary>
public sealed class DataCleanupServiceTests : BookingTestBase
{
    private static readonly DateTime Later = new(2029, 1, 8, 9, 0, 0);
    private static readonly DateOnly Cutoff = DateOnly.FromDateTime(Later).AddYears(-1);

    private readonly DataCleanupService _cleanup;

    public DataCleanupServiceTests() => _cleanup = Scope.ServiceProvider.GetRequiredService<DataCleanupService>();

    private static DataCleanupRequest Req(DataCleanupSection section, DataCleanupMode mode = DataCleanupMode.Delete, DateOnly? cutoff = null) =>
        new(section, mode, cutoff ?? Cutoff);

    private async Task<int> RunAsync(DataCleanupRequest request)
    {
        var result = await _cleanup.RunAsync(Admin, request);
        Assert.True(result.Succeeded, result.Problem?.ToString());
        return result.Count;
    }

    private async Task<int> PreviewAsync(DataCleanupRequest request) => (await _cleanup.PreviewAsync(Admin, request)).Count;

    private async Task<ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();

    private async Task<int> CreateEventAsync(DateTime start, bool registration = false)
    {
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        var result = await events.SaveAsync(Admin, null, null, new EventInput("Introduction", null, start, start.AddHours(2), 5, null,
            Assistant.Id, [], new EventRegistrationInput(registration)), null);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Anonymize_old_bookings_keeps_usage_and_removes_personal_data()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var old = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer) with { Note = "PLA" });
        F.Time.SetLocal(Later.AddDays(-7));
        var recent = await BookAsync(Jdoe, Request(Jdoe, At(Later.AddDays(-7).Date, "13:00"), At(Later.AddDays(-7).Date, "14:00"), printer)
            with { Note = "PETG" });
        F.Time.SetLocal(Later);

        Assert.Equal(1, await PreviewAsync(Req(DataCleanupSection.Bookings, DataCleanupMode.Anonymize)));
        Assert.Equal("PLA", (await LoadAsync(old))!.Note);
        Assert.Equal(1, await RunAsync(Req(DataCleanupSection.Bookings, DataCleanupMode.Anonymize)));

        var anonymized = (await LoadAsync(old))!;
        Assert.Equal((null, null, null), (anonymized.UserId, anonymized.BookedById, anonymized.Note));
        Assert.Equal([printer], anonymized.Items.Select(i => i.ResourceId));
        await using var db = await DbAsync();
        Assert.False(await db.BookingChanges.AnyAsync(c => c.BookingId == old));
        Assert.Equal("PETG", (await LoadAsync(recent))!.Note);
        Assert.Equal(0, await PreviewAsync(Req(DataCleanupSection.Bookings, DataCleanupMode.Anonymize)));
    }

    [Fact]
    public async Task Delete_old_bookings_keeps_recent_ones()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var old = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        F.Time.SetLocal(Later.AddDays(-7));
        var recent = await BookAsync(Jdoe, At(Later.AddDays(-7).Date, "13:00"), At(Later.AddDays(-7).Date, "14:00"), printer);
        F.Time.SetLocal(Later);

        Assert.Equal(1, await RunAsync(Req(DataCleanupSection.Bookings)));

        Assert.Null(await LoadAsync(old));
        Assert.NotNull(await LoadAsync(recent));
    }

    [Fact]
    public async Task Preview_and_run_are_rejected_without_permission_or_with_a_future_cutoff()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var old = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        F.Time.SetLocal(Later);

        Assert.Equal(DataCleanupProblem.NotPermitted, (await _cleanup.RunAsync(P(Jdoe), Req(DataCleanupSection.Bookings))).Problem);
        Assert.Equal(DataCleanupProblem.NotPermitted, (await _cleanup.PreviewAsync(P(Jdoe), Req(DataCleanupSection.Bookings))).Problem);
        var tomorrow = DateOnly.FromDateTime(Later).AddDays(1);
        Assert.Equal(DataCleanupProblem.CutoffInFuture, (await _cleanup.RunAsync(Admin, Req(DataCleanupSection.Bookings, cutoff: tomorrow))).Problem);
        Assert.Equal(DataCleanupProblem.ModeNotSupported,
            (await _cleanup.RunAsync(Admin, Req(DataCleanupSection.EventLog, DataCleanupMode.Anonymize))).Problem);
        Assert.NotNull(await LoadAsync(old));
    }

    [Fact]
    public async Task Old_blocked_times_are_deleted_and_the_cleanup_is_recorded()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var blocked = Scope.ServiceProvider.GetRequiredService<BlockedTimeService>();
        Assert.True((await blocked.SaveAsync(Admin, null, null, new BlockedTimeInput([printer], At(Monday, "13:00"), At(Monday, "15:00"), null, "Maintenance"),
            null)).Succeeded);
        Assert.True((await blocked.SaveAsync(Admin, null, null, new BlockedTimeInput([printer], At(Monday, "16:00"), null, null, "Broken"),
            null)).Succeeded);
        F.Time.SetLocal(Later);

        Assert.Equal(1, await RunAsync(Req(DataCleanupSection.BlockedTimes)));

        await using var db = await DbAsync();
        Assert.Equal(["Broken"], await db.BlockedTimes.Select(b => b.Reason).ToListAsync());
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.System.DataCleanedUp);
        Assert.Equal(("admin", "BlockedTimes", "Delete", Cutoff.ToString("yyyy-MM-dd"), "1"),
            (entry.ActorName, entry.Details[EventDetailKeys.Section], entry.Details[EventDetailKeys.Mode], entry.Details[EventDetailKeys.Cutoff],
                entry.Details[EventDetailKeys.Count]));
    }

    [Fact]
    public async Task Event_log_entries_before_the_cutoff_are_deleted()
    {
        await InitAsync();
        F.Time.SetLocal(Later.AddDays(-40));
        await Scope.ServiceProvider.GetRequiredService<IEventRecorder>().RecordAsync(new EventRecord(EventLevel.Information, EventCategory.System,
            EventTypes.System.UnhandledException));
        F.Time.SetLocal(Later.AddDays(-10));
        await Scope.ServiceProvider.GetRequiredService<IEventRecorder>().RecordAsync(new EventRecord(EventLevel.Information, EventCategory.System,
            EventTypes.System.UnhandledException));
        F.Time.SetLocal(Later);
        var cutoff = DateOnly.FromDateTime(Later).AddDays(-30);
        var before = (await F.EventsAsync()).Count;

        Assert.Equal(before - 1, await RunAsync(Req(DataCleanupSection.EventLog, cutoff: cutoff)));

        var left = await F.EventsAsync();
        Assert.Equal([EventTypes.System.UnhandledException, EventTypes.System.DataCleanedUp], left.Select(e => e.Type));
    }

    [Fact]
    public async Task Anonymize_old_events_keeps_registrations_without_participants()
    {
        await InitAsync();
        var id = await CreateEventAsync(At(Monday.AddDays(1), "13:00"), registration: true);
        var registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
        Assert.True((await registrations.RegisterAsync(P(Jdoe), id, new Dictionary<string, string?>(), true)).Succeeded);
        F.Time.SetLocal(Later);

        Assert.Equal(1, await PreviewAsync(Req(DataCleanupSection.Events, DataCleanupMode.Anonymize)));
        Assert.Equal(1, await RunAsync(Req(DataCleanupSection.Events, DataCleanupMode.Anonymize)));

        await using var db = await DbAsync();
        var registration = await db.EventRegistrations.SingleAsync();
        Assert.Equal((null, EventRegistrationStatus.Registered), (registration.UserId, registration.Status));
        Assert.True(await db.Events.AnyAsync(e => e.Id == id));
    }

    [Fact]
    public async Task Delete_old_events_removes_their_bookings_and_registrations()
    {
        await InitAsync();
        await CreateResourceAsync("Printer");
        var id = await CreateEventAsync(At(Monday.AddDays(1), "13:00"), registration: true);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<EventRegistrationService>()
            .RegisterAsync(P(Jdoe), id, new Dictionary<string, string?>(), true)).Succeeded);
        F.Time.SetLocal(Later);

        Assert.Equal(1, await RunAsync(Req(DataCleanupSection.Events)));

        await using var db = await DbAsync();
        Assert.False(await db.Events.AnyAsync());
        Assert.False(await db.EventRegistrations.AnyAsync());
        Assert.False(await db.Bookings.AnyAsync(b => b.EventId != null));
    }

    [Fact]
    public async Task Inactive_accounts_are_deleted_except_administrators_and_the_actor()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var booking = await BookAsync(Ben, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        F.Time.SetLocal(Later);
        await Scope.ServiceProvider.GetRequiredService<AccountActivity>().SignedInAsync(Jdoe.Id);

        // admin (actor and administrator), jdoe (active) stay; anna, ben, assistant were never active since January 2027.
        Assert.Equal(3, await PreviewAsync(Req(DataCleanupSection.Accounts, DataCleanupMode.Anonymize)));
        Assert.Equal(3, await RunAsync(Req(DataCleanupSection.Accounts, DataCleanupMode.Anonymize)));

        await using var db = await DbAsync();
        Assert.Equal(["admin", "jdoe"], await db.Users.OrderBy(u => u.UserName).Select(u => u.UserName).ToListAsync());
        var kept = (await LoadAsync(booking))!;
        Assert.Null(kept.UserId);
        var deleted = (await F.EventsAsync()).Where(e => e.Type == EventTypes.Authentication.AccountDeleted).ToList();
        Assert.Equal(3, deleted.Count);
        Assert.All(deleted, e => Assert.Equal(("admin", null), (e.ActorName, e.SubjectName)));
    }

    [Fact]
    public async Task Inactive_accounts_with_delete_owned_data_lose_their_bookings()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var booking = await BookAsync(Ben, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        F.Time.SetLocal(Later);

        await RunAsync(Req(DataCleanupSection.Accounts));

        Assert.Null(await LoadAsync(booking));
    }

    [Fact]
    public async Task Accounts_and_event_log_need_further_permissions_and_skip_accounts_with_more_permissions()
    {
        await InitAsync();
        var roles = F.Roles(Scope);
        var cleanup = (await roles.SaveAsync(Admin, null, "Cleanup", [Permissions.CleanUpData])).Id!;
        var userCleanup = (await roles.SaveAsync(Admin, null, "User cleanup",
            [Permissions.CleanUpData, Permissions.ManageUsers, Permissions.BookResources])).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, cleanup, Anna.Id)).Succeeded);
        Assert.True((await roles.AddMemberAsync(Admin, userCleanup, Jdoe.Id)).Succeeded);
        F.Time.SetLocal(Later);

        Assert.Equal([DataCleanupSection.Bookings, DataCleanupSection.Events, DataCleanupSection.BlockedTimes],
            await _cleanup.PermittedSectionsAsync(P(Anna)));
        Assert.Equal(DataCleanupProblem.NotPermitted, (await _cleanup.PreviewAsync(P(Anna), Req(DataCleanupSection.Accounts))).Problem);
        Assert.Equal(DataCleanupProblem.NotPermitted, (await _cleanup.RunAsync(P(Anna), Req(DataCleanupSection.EventLog))).Problem);

        // jdoe may manage anna and ben (members) but not assistant (staff permissions jdoe lacks).
        Assert.Equal(2, (await _cleanup.PreviewAsync(P(Jdoe), Req(DataCleanupSection.Accounts, DataCleanupMode.Anonymize))).Count);
        Assert.Equal(2, (await _cleanup.RunAsync(P(Jdoe), Req(DataCleanupSection.Accounts, DataCleanupMode.Anonymize))).Count);
        await using var db = await DbAsync();
        Assert.Equal(["admin", "assistant", "jdoe"], await db.Users.OrderBy(u => u.UserName).Select(u => u.UserName).ToListAsync());
    }

    [Fact]
    public async Task Anonymize_old_events_also_anonymizes_their_bookings()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        var start = At(Monday.AddDays(1), "13:00");
        Assert.True((await events.SaveAsync(Admin, null, null, new EventInput("Introduction", null, start, start.AddHours(2), 5, null,
            Assistant.Id, [new EventResourceInput(printer, EventResourceMode.Use, null)], new EventRegistrationInput(false)), null)).Succeeded);
        F.Time.SetLocal(Later);

        Assert.Equal(1, await PreviewAsync(Req(DataCleanupSection.Events, DataCleanupMode.Anonymize)));
        Assert.Equal(1, await RunAsync(Req(DataCleanupSection.Events, DataCleanupMode.Anonymize)));

        await using var db = await DbAsync();
        var booking = await db.Bookings.SingleAsync();
        Assert.Equal((null, (string?)null), (booking.UserId, booking.BookedById));
        Assert.False(await db.BookingChanges.AnyAsync());
    }

    [Fact]
    public async Task Account_deletion_removes_the_name_from_log_entries_by_id_and_by_name_ignoring_case()
    {
        await InitAsync();
        await using (var db = await DbAsync())
        {
            foreach (var details in new[]
                     {
                         new Dictionary<string, string> { [EventDetailKeys.UserName] = "oldben", [EventDetailKeys.UserId] = Ben.Id },
                         new Dictionary<string, string> { [EventDetailKeys.UserName] = "BEN" },
                         new Dictionary<string, string> { [EventDetailKeys.UserName] = "anna" },
                     })
            {
                db.EventLogEntries.Add(new EventLogEntry
                {
                    OccurredAt = F.Time.GetUtcNow().UtcDateTime, Level = EventLevel.Warning, Category = EventCategory.Authentication,
                    Type = EventTypes.Authentication.SignInFailed, Details = details,
                });
            }

            await db.SaveChangesAsync();
        }

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, false)).Succeeded);

        await using var check = await DbAsync();
        var names = (await check.EventLogEntries.Where(e => e.Type == EventTypes.Authentication.SignInFailed).OrderBy(e => e.Id).ToListAsync())
            .Select(e => e.Details[EventDetailKeys.UserName]);
        Assert.Equal(["", "", "anna"], names);
    }

    [Fact]
    public async Task Own_account_deletion_runs_the_deletion_participants()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        var past = await BookAsync(Ben, Request(Ben, At(Monday, "13:00"), At(Monday, "14:00"), printer) with { Note = "PLA" });
        var upcoming = await BookAsync(Ben, Request(Ben, At(Monday, "15:00"), At(Monday, "16:00"), printer));
        F.Time.SetLocal(At(Monday, "14:30"));

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteOwnAccountAsync(Ben.Id)).Succeeded);

        var kept = (await LoadAsync(past))!;
        Assert.Equal((null, (string?)null), (kept.UserId, kept.Note));
        Assert.Null(await LoadAsync(upcoming));
        Assert.Null(Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Authentication.AccountDeleted).SubjectName);
    }

    [Fact]
    public async Task System_run_needs_no_actor()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Printer");
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        F.Time.SetLocal(Later);

        var result = await _cleanup.RunAsSystemAsync(Req(DataCleanupSection.Bookings));

        Assert.Equal(1, result.Count);
        Assert.Null(Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.System.DataCleanedUp).ActorUserId);
    }
}
