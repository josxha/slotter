using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Materials;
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

        if (request.Section == DataCleanupSection.Accounts)
        {
            return new DataCleanupResult((await InactiveAccountsAsync(request, actor, ct)).Count);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return new DataCleanupResult(await CountAsync(db, request, ct));
    }

    public async Task<DataCleanupResult> RunAsync(ClaimsPrincipal actor, DataCleanupRequest request, CancellationToken ct = default) =>
        await CheckAsync(actor, request, ct) is { } problem
            ? DataCleanupResult.Fail(problem)
            : await RunCoreAsync(actor, request, ct);

    /// <summary>Run without an acting user, for a scheduled job in this assembly; checks the cutoff and mode, not permissions.</summary>
    internal async Task<DataCleanupResult> RunAsSystemAsync(DataCleanupRequest request, CancellationToken ct = default) =>
        DataCleanupRules.Check(request, Today) is { } problem
            ? DataCleanupResult.Fail(problem)
            : await RunCoreAsync(null, request, ct);

    /// <summary>The sections <paramref name="actor"/> may clean up, in display order.</summary>
    public async Task<List<DataCleanupSection>> PermittedSectionsAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        var permitted = new List<DataCleanupSection>();
        foreach (var section in Enum.GetValues<DataCleanupSection>())
        {
            if (await IsPermittedAsync(actor, section, ct))
            {
                permitted.Add(section);
            }
        }

        return permitted;
    }

    /// <summary>Permission each section needs besides <see cref="Permissions.CleanUpData"/>.</summary>
    public static string? ExtraPermission(DataCleanupSection section) => section switch
    {
        DataCleanupSection.Accounts => Permissions.ManageUsers,
        DataCleanupSection.EventLog => Permissions.ViewEventLog,
        _ => null,
    };

    private DateOnly Today => DateOnly.FromDateTime(clock.Now);

    private async Task<bool> IsPermittedAsync(ClaimsPrincipal actor, DataCleanupSection section, CancellationToken ct) =>
        actor.UserId() is { Length: > 0 } userId
        && await permissions.HasPermissionAsync(userId, Permissions.CleanUpData, ct)
        && (ExtraPermission(section) is not { } extra || await permissions.HasPermissionAsync(userId, extra, ct));

    private async Task<DataCleanupProblem?> CheckAsync(ClaimsPrincipal actor, DataCleanupRequest request, CancellationToken ct) =>
        !await IsPermittedAsync(actor, request.Section, ct) ? DataCleanupProblem.NotPermitted : DataCleanupRules.Check(request, Today);

    private async Task<DataCleanupResult> RunCoreAsync(ClaimsPrincipal? actor, DataCleanupRequest request, CancellationToken ct)
    {
        int count;
        try
        {
            count = request.Section == DataCleanupSection.Accounts
                ? await DeleteAccountsAsync(request, actor, ct)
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

        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.System, EventTypes.System.DataCleanedUp,
            actor is null ? null : EventActor.From(actor),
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
            DataCleanupSection.Events when anonymize => await RegistrationAnonymizer.AnonymizeAsync(db, Registrations(db, request), ct)
                                                         + await BookingAnonymizer.AnonymizeAsync(db, EventBookings(db, request), ct),
            DataCleanupSection.Events => await DeleteEventsAsync(db, request, ct),
            DataCleanupSection.BlockedTimes => await BlockedTimes(db, request).ExecuteDeleteAsync(ct),
            DataCleanupSection.EventLog => await EventLogEntries(db, request).ExecuteDeleteAsync(ct),
            DataCleanupSection.MaterialSales when anonymize => await MaterialSaleAnonymizer.AnonymizeAsync(db, MaterialSales(db, request), ct),
            DataCleanupSection.MaterialSales => await MaterialSaleAnonymizer.DeleteAsync(db, MaterialSales(db, request), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
        await tx.CommitAsync(ct);
        return count;
    }

    private async Task<int> CountAsync(ApplicationDbContext db, DataCleanupRequest request, CancellationToken ct)
    {
        var anonymize = request.Mode == DataCleanupMode.Anonymize;
        return request.Section switch
        {
            DataCleanupSection.Bookings when anonymize => await BookingAnonymizer.WithPersonalData(db, Bookings(db, request)).CountAsync(ct),
            DataCleanupSection.Bookings => await Bookings(db, request).CountAsync(ct),
            DataCleanupSection.Events when anonymize => await RegistrationAnonymizer.WithPersonalData(db, Registrations(db, request)).CountAsync(ct)
                                                         + await BookingAnonymizer.WithPersonalData(db, EventBookings(db, request)).CountAsync(ct),
            DataCleanupSection.Events => await Events(db, request).CountAsync(ct),
            DataCleanupSection.BlockedTimes => await BlockedTimes(db, request).CountAsync(ct),
            DataCleanupSection.EventLog => await EventLogEntries(db, request).CountAsync(ct),
            DataCleanupSection.MaterialSales when anonymize =>
                await MaterialSaleAnonymizer.WithPersonalData(db, MaterialSales(db, request)).CountAsync(ct),
            DataCleanupSection.MaterialSales => await MaterialSales(db, request).CountAsync(ct),
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
    }

    /// <summary>
    /// Ids of accounts without activity before the cutoff, except administrators, the actor and accounts the actor may not manage
    /// (<see cref="UserAdminService.CanManageAccountAsync"/>: they hold permissions the actor lacks).
    /// </summary>
    private async Task<List<string>> InactiveAccountsAsync(DataCleanupRequest request, ClaimsPrincipal? actor, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ids = await InactiveAccounts(db, request, actor?.UserId()).Select(u => u.Id).ToListAsync(ct);
        if (actor is null)
        {
            return ids;
        }

        var userAdmin = scope.ServiceProvider.GetRequiredService<UserAdminService>();
        var manageable = new List<string>();
        foreach (var id in ids)
        {
            if (await userAdmin.CanManageAccountAsync(actor, id, ct))
            {
                manageable.Add(id);
            }
        }

        return manageable;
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

    private static IQueryable<Booking> EventBookings(ApplicationDbContext db, DataCleanupRequest request) =>
        db.Bookings.Where(b => b.EventId != null && Events(db, request).Select(e => e.Id).Contains(b.EventId.Value));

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

    private IQueryable<MaterialSale> MaterialSales(ApplicationDbContext db, DataCleanupRequest request)
    {
        var cutoff = DataCleanupRules.UtcStart(request.Cutoff, clock.Zone);
        return db.MaterialSales.Where(s => s.SoldAt < cutoff);
    }

    /// <summary>Event bookings only lose their event link on event deletion (foreign key set null), so they are deleted first.</summary>
    private static async Task<int> DeleteEventsAsync(ApplicationDbContext db, DataCleanupRequest request, CancellationToken ct)
    {
        var ids = await Events(db, request).Select(e => e.Id).ToListAsync(ct);
        await db.Bookings.Where(b => b.EventId != null && ids.Contains(b.EventId.Value)).ExecuteDeleteAsync(ct);
        return await db.Events.Where(e => ids.Contains(e.Id)).ExecuteDeleteAsync(ct);
    }

    /// <summary>Deletes the accounts like single deletion, in one transaction; returns -1 if one fails (nothing deleted).</summary>
    private async Task<int> DeleteAccountsAsync(DataCleanupRequest request, ClaimsPrincipal? actor, CancellationToken ct)
    {
        var ids = await InactiveAccountsAsync(request, actor, ct);
        using var scope = scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ApplicationDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var userAdmin = services.GetRequiredService<UserAdminService>();
        var deleteOwnedData = request.Mode == DataCleanupMode.Delete;
        var deleted = new List<ApplicationUser>();
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            foreach (var user in await db.Users.Where(u => ids.Contains(u.Id)).ToListAsync(ct))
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
            await userAdmin.RecordDeletedAsync(actor is null ? null : EventActor.From(actor), user, deleteOwnedData, ct);
        }

        return deleted.Count;
    }
}
