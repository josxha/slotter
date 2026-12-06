using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Users;

namespace Slotter.DataCleanup;

/// <summary>
/// Deletes or anonymizes old data per <see cref="DataCleanupSection"/> before a cutoff date. Each run is one transaction and is
/// recorded as <see cref="EventTypes.System.DataCleanedUp"/>. A scheduled job can call <see cref="RunAsSystemAsync"/>.
/// </summary>
public sealed class DataCleanupService(
    IServiceScopeFactory scopeFactory,
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events,
    ILogger<DataCleanupService> logger)
{
    /// <summary>Number of records a run would affect; changes nothing.</summary>
    public async Task<DataCleanupResult> PreviewAsync(ClaimsPrincipal actor, DataCleanupRequest request, CancellationToken ct = default)
    {
        if (await CheckAsync(actor, request, ct) is { } problem)
        {
            return DataCleanupResult.Fail(problem);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return new DataCleanupResult(await CountAsync(db, request, actor.UserId(), ct));
    }

    public async Task<DataCleanupResult> RunAsync(ClaimsPrincipal actor, DataCleanupRequest request, CancellationToken ct = default) =>
        await CheckAsync(actor, request, ct) is { } problem
            ? DataCleanupResult.Fail(problem)
            : await RunCoreAsync(EventActor.From(actor), actor.UserId(), request, ct);

    /// <summary>Run without an acting user, for a scheduled job; checks the cutoff and mode, not permissions.</summary>
    public async Task<DataCleanupResult> RunAsSystemAsync(DataCleanupRequest request, CancellationToken ct = default) =>
        DataCleanupRules.Check(request, Today) is { } problem
            ? DataCleanupResult.Fail(problem)
            : await RunCoreAsync(null, null, request, ct);

    private DateOnly Today => DateOnly.FromDateTime(clock.Now);

    private async Task<DataCleanupProblem?> CheckAsync(ClaimsPrincipal actor, DataCleanupRequest request, CancellationToken ct) =>
        actor.UserId() is not { Length: > 0 } userId || !await permissions.HasPermissionAsync(userId, Permissions.CleanUpData, ct)
            ? DataCleanupProblem.NotPermitted
            : DataCleanupRules.Check(request, Today);

    private async Task<DataCleanupResult> RunCoreAsync(EventActor? actor, string? actorId, DataCleanupRequest request, CancellationToken ct)
    {
        int count;
        try
        {
            count = request.Section == DataCleanupSection.Accounts
                ? await DeleteAccountsAsync(request, actor, actorId, ct)
                : await RunInTransactionAsync(request, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Data cleanup of {Section} before {Cutoff} failed.", request.Section, request.Cutoff);
            return DataCleanupResult.Fail(DataCleanupProblem.Failed);
        }

        if (count < 0)
        {
            return DataCleanupResult.Fail(DataCleanupProblem.Failed);
        }

        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.System, EventTypes.System.DataCleanedUp, actor,
            Details: new Dictionary<string, string>
            {
                [EventDetailKeys.Section] = request.Section.ToString(),
                [EventDetailKeys.Mode] = request.Mode.ToString(),
                [EventDetailKeys.Cutoff] = request.Cutoff.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                [EventDetailKeys.Count] = count.ToString(CultureInfo.InvariantCulture),
            }), ct);
        return new DataCleanupResult(count);
    }

    private async Task<int> RunInTransactionAsync(DataCleanupRequest request, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var anonymize = request.Mode == DataCleanupMode.Anonymize;
        var count = request.Section switch
        {
            DataCleanupSection.Bookings when anonymize => await BookingAnonymizer.AnonymizeAsync(db, Bookings(db, request), ct),
            DataCleanupSection.Bookings => await Bookings(db, request).ExecuteDeleteAsync(ct),
            DataCleanupSection.Events when anonymize => await RegistrationAnonymizer.AnonymizeAsync(db, Registrations(db, request), ct),
            DataCleanupSection.Events => await DeleteEventsAsync(db, request, ct),
            DataCleanupSection.BlockedTimes => await BlockedTimes(db, request).ExecuteDeleteAsync(ct),
            DataCleanupSection.EventLog => await EventLogEntries(db, request).ExecuteDeleteAsync(ct),
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
        await tx.CommitAsync(ct);
        return count;
    }

    private async Task<int> CountAsync(ApplicationDbContext db, DataCleanupRequest request, string? actorId, CancellationToken ct)
    {
        var anonymize = request.Mode == DataCleanupMode.Anonymize;
        return request.Section switch
        {
            DataCleanupSection.Accounts => await InactiveAccounts(db, request, actorId).CountAsync(ct),
            DataCleanupSection.Bookings when anonymize => await BookingAnonymizer.WithPersonalData(db, Bookings(db, request)).CountAsync(ct),
            DataCleanupSection.Bookings => await Bookings(db, request).CountAsync(ct),
            DataCleanupSection.Events when anonymize => await RegistrationAnonymizer.WithPersonalData(Registrations(db, request)).CountAsync(ct),
            DataCleanupSection.Events => await Events(db, request).CountAsync(ct),
            DataCleanupSection.BlockedTimes => await BlockedTimes(db, request).CountAsync(ct),
            DataCleanupSection.EventLog => await EventLogEntries(db, request).CountAsync(ct),
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
    }

    private IQueryable<ApplicationUser> InactiveAccounts(ApplicationDbContext db, DataCleanupRequest request, string? actorId)
    {
        var cutoff = DataCleanupRules.UtcStart(request.Cutoff, clock.Zone);
        var administrators = db.UserRoles.Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.NormalizedName })
            .Where(x => x.NormalizedName == Roles.NormalizedAdministrator).Select(x => x.UserId);
        return db.Users.Where(u => (u.LastActivityAt ?? u.CreatedAt) < cutoff && u.Id != actorId && !administrators.Contains(u.Id));
    }

    private static IQueryable<Booking> Bookings(ApplicationDbContext db, DataCleanupRequest request)
    {
        var cutoff = DataCleanupRules.LocalStart(request.Cutoff);
        return db.Bookings.Where(b => b.EventId == null && b.End < cutoff);
    }

    private static IQueryable<Event> Events(ApplicationDbContext db, DataCleanupRequest request)
    {
        var cutoff = DataCleanupRules.LocalStart(request.Cutoff);
        return db.Events.Where(e => e.End < cutoff);
    }

    private static IQueryable<EventRegistration> Registrations(ApplicationDbContext db, DataCleanupRequest request) =>
        db.EventRegistrations.Where(r => Events(db, request).Select(e => e.Id).Contains(r.EventId));

    private static IQueryable<Slotter.BlockedTimes.BlockedTime> BlockedTimes(ApplicationDbContext db, DataCleanupRequest request)
    {
        var cutoff = DataCleanupRules.LocalStart(request.Cutoff);
        return db.BlockedTimes.Where(b => b.EventId == null && b.End != null && b.End < cutoff);
    }

    private IQueryable<EventLogEntry> EventLogEntries(ApplicationDbContext db, DataCleanupRequest request)
    {
        var cutoff = DataCleanupRules.UtcStart(request.Cutoff, clock.Zone);
        return db.EventLogEntries.Where(e => e.OccurredAt < cutoff);
    }

    /// <summary>Event bookings only lose their event link on event deletion (foreign key set null), so they are deleted first.</summary>
    private static async Task<int> DeleteEventsAsync(ApplicationDbContext db, DataCleanupRequest request, CancellationToken ct)
    {
        var ids = await Events(db, request).Select(e => e.Id).ToListAsync(ct);
        await db.Bookings.Where(b => b.EventId != null && ids.Contains(b.EventId.Value)).ExecuteDeleteAsync(ct);
        return await db.Events.Where(e => ids.Contains(e.Id)).ExecuteDeleteAsync(ct);
    }

    /// <summary>Deletes the accounts like single deletion, in one transaction; returns -1 if one fails (nothing deleted).</summary>
    private async Task<int> DeleteAccountsAsync(DataCleanupRequest request, EventActor? actor, string? actorId, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ApplicationDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var userAdmin = services.GetRequiredService<UserAdminService>();
        var deleteOwnedData = request.Mode == DataCleanupMode.Delete;
        var deleted = new List<ApplicationUser>();
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            foreach (var user in await InactiveAccounts(db, request, actorId).ToListAsync(ct))
            {
                if (await userAdmin.DeleteInTransactionAsync(services, users, user, deleteOwnedData, ct) is { } failed)
                {
                    logger.LogError("Data cleanup: deleting account {UserId} failed: {Issues}.", user.Id,
                        string.Join(", ", failed.Issues.Select(i => i.Code)));
                    return -1;
                }

                deleted.Add(user);
            }

            await tx.CommitAsync(ct);
        }

        foreach (var user in deleted)
        {
            await userAdmin.RecordDeletedAsync(actor, user, deleteOwnedData, ct);
        }

        return deleted.Count;
    }
}
