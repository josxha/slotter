using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.OpeningHours;

namespace Slotter.Bookables;

/// <summary>Outcome of a change. Empty <see cref="Errors"/> = success.</summary>
public sealed record ResourceResult(IReadOnlyList<ResourceIssue> Errors, int? Id = null)
{
    public bool Succeeded => Errors.Count == 0;

    public static ResourceResult Fail(string code, string field = ResourceFields.General, params object[] args) =>
        new([new ResourceIssue(code, field, args)]);
}

public sealed record ResourceSummary(
    int Id,
    string Name,
    decimal PricePerHour,
    int Instances,
    string DefaultSchedule,
    bool BookableByAll,
    IReadOnlyList<string> AccessRoles);

public sealed record NamedItem<TId>(TId Id, string Name);

/// <summary>
/// Manages resources and runs the booking rule check. Pages guard access with <see cref="Permissions.ManageResources"/>;
/// changes are recorded in the event log.
/// </summary>
public sealed class ResourceService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissionStore,
    OpeningHoursService openingHours,
    IEventRecorder events)
{
    /// <summary>All resources sorted by name.</summary>
    public async Task<List<ResourceSummary>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Resources.AsNoTracking()
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.PricePerHour,
                r.Instances,
                Schedule = r.DefaultSchedule!.Name,
                r.BookableByAll,
                Roles = r.Roles.Where(x => x.Kind == ResourceRoleKind.Access)
                    .Join(db.Roles, x => x.RoleId, role => role.Id, (_, role) => role.Name ?? "")
                    .ToList(),
            })
            .ToListAsync(ct);
        return rows
            .Select(r => new ResourceSummary(r.Id, r.Name, r.PricePerHour, r.Instances, r.Schedule, r.BookableByAll,
                r.Roles.Order(StringComparer.CurrentCultureIgnoreCase).ToList()))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>One resource with materials, roles and role schedules, or null.</summary>
    public async Task<Resource?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resource = await db.Resources.AsNoTracking()
            .Include(r => r.Materials)
            .Include(r => r.Roles)
            .Include(r => r.RoleSchedules)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == id, ct);
        resource?.Materials.Sort((a, b) => a.Id.CompareTo(b.Id));
        return resource;
    }

    /// <summary>Roles for the selection lists, sorted by name.</summary>
    public async Task<List<NamedItem<string>>> GetRolesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking().Select(r => new NamedItem<string>(r.Id, r.Name ?? "")).ToListAsync(ct);
        return roles.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Opening hours schedules for the selection lists, sorted by name.</summary>
    public async Task<List<NamedItem<int>>> GetSchedulesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var schedules = await db.OpeningHoursSchedules.AsNoTracking().Select(s => new NamedItem<int>(s.Id, s.Name)).ToListAsync(ct);
        return schedules.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Creates (<see cref="Resource.Id"/> = 0) or updates a resource; child collections are replaced.</summary>
    public async Task<ResourceResult> SaveAsync(ClaimsPrincipal actor, Resource input, CancellationToken ct = default)
    {
        var issues = ResourceRules.NormalizeAndValidate(input);
        if (issues.Count > 0)
        {
            return new ResourceResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.Resources.AnyAsync(r => r.NormalizedName == input.NormalizedName && r.Id != input.Id, ct))
        {
            return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
        }

        if (await MissingReferenceAsync(db, input, ct) is { } missing)
        {
            return missing;
        }

        Resource entity;
        if (input.Id == 0)
        {
            entity = new Resource();
            db.Resources.Add(entity);
        }
        else
        {
            var existing = await db.Resources
                .Include(r => r.Materials)
                .Include(r => r.Roles)
                .Include(r => r.RoleSchedules)
                .AsSplitQuery()
                .FirstOrDefaultAsync(r => r.Id == input.Id, ct);
            if (existing is null)
            {
                return ResourceResult.Fail(ResourceIssueCodes.ResourceNotFound);
            }

            entity = existing;
        }

        Copy(input, entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent insert of the same name or a concurrent delete of a role or schedule hit a constraint.
            await using var check = await dbFactory.CreateDbContextAsync(ct);
            if (await check.Resources.AnyAsync(r => r.NormalizedName == input.NormalizedName && r.Id != input.Id, ct))
            {
                return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
            }

            if (await MissingReferenceAsync(check, input, ct) is { } missingNow)
            {
                return missingNow;
            }

            throw;
        }

        await RecordAsync(actor, input.Id == 0 ? EventTypes.Resources.Created : EventTypes.Resources.Changed, entity);
        return new ResourceResult([], entity.Id);
    }

    /// <summary>Deletes a resource with its materials, role assignments and role schedules.</summary>
    public async Task<ResourceResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resource = await db.Resources.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (resource is null)
        {
            return ResourceResult.Fail(ResourceIssueCodes.ResourceNotFound);
        }

        db.Resources.Remove(resource);
        await db.SaveChangesAsync(ct);
        await RecordAsync(actor, EventTypes.Resources.Deleted, resource);
        return new ResourceResult([]);
    }

    /// <summary>
    /// Booking rule check for <paramref name="bookingUserId"/> booking for <paramref name="targetUserId"/>.
    /// Roles and permissions are read from the database on every call, so changes apply immediately.
    /// Null if the resource does not exist; only <see cref="BookingViolation.UserNotFound"/> if a user does not exist.
    /// </summary>
    public async Task<List<BookingViolation>?> CheckBookingAsync(
        string bookingUserId, string targetUserId, int resourceId, DateTime start, DateTime end, int? materialId, CancellationToken ct = default)
    {
        var resource = await GetAsync(resourceId, ct);
        if (resource is null)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var userIds = new[] { bookingUserId, targetUserId };
        if (await db.Users.CountAsync(u => userIds.Contains(u.Id), ct) != userIds.Distinct().Count())
        {
            return [BookingViolation.UserNotFound];
        }

        var booker = await PartyAsync(db, bookingUserId, includeBookForOthers: true, ct);
        var target = bookingUserId == targetUserId ? booker : await PartyAsync(db, targetUserId, includeBookForOthers: false, ct);

        var ids = BookingRules.ApplicableScheduleIds(resource, target);
        var schedules = new Dictionary<int, OpeningHoursSchedule>();
        foreach (var scheduleId in ids)
        {
            if (await openingHours.GetAsync(scheduleId, ct) is { } schedule)
            {
                schedules[scheduleId] = schedule;
            }
        }

        return BookingRules.Check(resource, booker, target, start, end, materialId, schedules);
    }

    /// <summary>Roles and flags of a user. "Book for others" is only queried for the booking user.</summary>
    private async Task<BookingParty> PartyAsync(ApplicationDbContext db, string userId, bool includeBookForOthers, CancellationToken ct)
    {
        var roleIds = await db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToListAsync(ct);
        var isAdministrator = await permissionStore.IsAdministratorAsync(userId, ct);
        var mayBookForOthers = isAdministrator
            || (includeBookForOthers && await permissionStore.HasPermissionAsync(userId, Permissions.BookForOthers, ct));
        return new BookingParty(userId, roleIds.ToHashSet(), isAdministrator, mayBookForOthers);
    }

    /// <summary>Error if a referenced role or schedule does not exist, otherwise null.</summary>
    private static async Task<ResourceResult?> MissingReferenceAsync(ApplicationDbContext db, Resource input, CancellationToken ct)
    {
        var roleIds = input.Roles.Select(r => r.RoleId).Concat(input.RoleSchedules.Select(r => r.RoleId)).Distinct().ToList();
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownRole);
        }

        var scheduleIds = input.RoleSchedules.Select(r => r.ScheduleId).Append(input.DefaultScheduleId).Distinct().ToList();
        if (await db.OpeningHoursSchedules.CountAsync(s => scheduleIds.Contains(s.Id), ct) != scheduleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownSchedule, ResourceFields.Schedule);
        }

        return null;
    }

    private static void Copy(Resource from, Resource to)
    {
        to.Name = from.Name;
        to.NormalizedName = from.NormalizedName;
        to.Description = from.Description;
        to.PricePerHour = from.PricePerHour;
        to.Instances = from.Instances;
        to.SlotMinutes = from.SlotMinutes;
        to.MinDurationMinutes = from.MinDurationMinutes;
        to.DefaultScheduleId = from.DefaultScheduleId;
        to.EndRule = from.EndRule;
        to.BookableByAll = from.BookableByAll;
        to.SelfBookingEveryone = from.SelfBookingEveryone;
        to.MaterialRequired = from.MaterialRequired;

        // Materials keep their id when edited, so later bookings can reference them.
        var keep = from.Materials.Where(m => m.Id != 0).Select(m => m.Id).ToHashSet();
        to.Materials.RemoveAll(m => !keep.Contains(m.Id));
        foreach (var m in from.Materials)
        {
            var target = m.Id == 0 ? null : to.Materials.FirstOrDefault(x => x.Id == m.Id);
            if (target is null)
            {
                target = new ResourceMaterial();
                to.Materials.Add(target);
            }

            target.Name = m.Name;
            target.NormalizedName = m.NormalizedName;
            target.PricePerHour = m.PricePerHour;
            target.PriceMode = m.PriceMode;
        }

        // Sync instead of replace: a removed and re-added row with the same key would conflict in the change tracker.
        to.Roles.RemoveAll(x => !from.Roles.Any(r => r.RoleId == x.RoleId && r.Kind == x.Kind));
        to.Roles.AddRange(from.Roles
            .Where(r => !to.Roles.Any(x => x.RoleId == r.RoleId && x.Kind == r.Kind))
            .Select(r => new ResourceRole { RoleId = r.RoleId, Kind = r.Kind })
            .ToList());
        to.RoleSchedules.RemoveAll(x => from.RoleSchedules.All(r => r.RoleId != x.RoleId));
        foreach (var rs in from.RoleSchedules)
        {
            var target = to.RoleSchedules.FirstOrDefault(x => x.RoleId == rs.RoleId);
            if (target is null)
            {
                to.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = rs.RoleId, ScheduleId = rs.ScheduleId });
            }
            else
            {
                target.ScheduleId = rs.ScheduleId;
            }
        }
    }

    private Task RecordAsync(ClaimsPrincipal actor, string type, Resource resource) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Resource, resource.Id.ToString(CultureInfo.InvariantCulture), resource.Name)));
}
