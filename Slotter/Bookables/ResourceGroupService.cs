using Slotter.Localization;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Bookables;

public sealed record ResourceGroupSummary(int Id, string Name, string? Description, int ResourceCount);

/// <summary>
/// Manages resource groups. Pages guard access with <see cref="Permissions.ManageResources"/>; changes are recorded in the event log.
/// </summary>
public sealed class ResourceGroupService(IDbContextFactory<ApplicationDbContext> dbFactory, IEventRecorder events,
    IOptions<Configuration.AppOptions> app)
{
    /// <summary>All groups sorted by name, with the number of resources.</summary>
    public async Task<List<ResourceGroupSummary>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = (await db.ResourceGroups.AsNoTracking()
            .Select(g => new { Group = g, Count = db.Resources.Count(r => r.GroupId == g.Id) })
            .ToListAsync(ct))
            .Select(x => new ResourceGroupSummary(x.Group.Id, x.Group.LocalName(), x.Group.LocalDescription(), x.Count))
            .ToList();
        return rows.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<ResourceGroup?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var group = await db.ResourceGroups.AsNoTracking().Include(g => g.FieldAssignments).ThenInclude(a => a.Field)
            .FirstOrDefaultAsync(g => g.Id == id, ct);
        group?.FieldAssignments.Sort((a, b) => a.Position.CompareTo(b.Position));
        return group;
    }

    /// <summary>Creates (<see cref="ResourceGroup.Id"/> = 0) or updates a group.</summary>
    public async Task<ResourceResult> SaveAsync(ClaimsPrincipal actor, ResourceGroup input, CancellationToken ct = default)
    {
        var issues = ResourceGroupRules.NormalizeAndValidate(input);
        issues.AddRange(ResourceFields.NormalizeTranslations(input.Translations, t => input.Translations = t, app.Value.ContentLanguage,
            ResourceGroup.NameMaxLength, ResourceGroup.DescriptionMaxLength));
        if (issues.Count > 0)
        {
            return new ResourceResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // Checks and the save run in one transaction; the write lock (WriteLock) serializes writers.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await IsDuplicateAsync(db, input, ct))
        {
            return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
        }

        var others = await db.ResourceGroups.AsNoTracking().Where(g => g.Id != input.Id)
            .Select(g => new ResourceGroup { Name = g.Name, Translations = g.Translations }).ToListAsync(ct);
        if (ResourceFields.DuplicateTranslation(input, others, app.Value.ContentLanguage) is { } duplicate)
        {
            return new ResourceResult([duplicate]);
        }

        if (await MissingReferenceAsync(db, input, ct) is { } missing)
        {
            return missing;
        }

        if (input.Id != 0 && await BrokenResourcesAsync(db, input, ct) is { Count: > 0 } broken)
        {
            return ResourceResult.Fail(ResourceIssueCodes.GroupBreaksResources, ResourceFields.General, string.Join(", ", broken));
        }

        if (await Bookings.BookingFieldService.CheckAssignmentsAsync(db, input.FieldAssignments, ct) is { } missingField)
        {
            return missingField;
        }

        ResourceGroup entity;
        if (input.Id == 0)
        {
            entity = new ResourceGroup();
            db.ResourceGroups.Add(entity);
        }
        else
        {
            if (await db.ResourceGroups.Include(g => g.FieldAssignments).FirstOrDefaultAsync(g => g.Id == input.Id, ct) is not { } existing)
            {
                return ResourceResult.Fail(ResourceIssueCodes.GroupNotFound);
            }

            entity = existing;
        }

        entity.Name = input.Name;
        entity.NormalizedName = input.NormalizedName;
        entity.Description = input.Description;
        entity.Translations = input.Translations;
        entity.Defaults = input.Defaults.Copy();
        entity.DefaultScheduleId = input.DefaultScheduleId;
        // Sync instead of replace: a removed and re-added row with the same key would conflict in the change tracker.
        entity.AccessRoles.RemoveAll(x => input.AccessRoles.All(r => r.RoleId != x.RoleId));
        entity.AccessRoles.AddRange(input.AccessRoles.Where(r => entity.AccessRoles.All(x => x.RoleId != r.RoleId))
            .Select(r => new ResourceGroupRole { RoleId = r.RoleId }).ToList());
        entity.RoleSchedules.RemoveAll(x => input.RoleSchedules.All(r => r.RoleId != x.RoleId));
        foreach (var rs in input.RoleSchedules)
        {
            if (entity.RoleSchedules.FirstOrDefault(x => x.RoleId == rs.RoleId) is { } target)
            {
                target.ScheduleId = rs.ScheduleId;
            }
            else
            {
                entity.RoleSchedules.Add(new ResourceGroupRoleSchedule { RoleId = rs.RoleId, ScheduleId = rs.ScheduleId });
            }
        }

        db.BookingFieldAssignments.RemoveRange(Bookings.BookingFieldSync.Apply(input.FieldAssignments, entity.FieldAssignments));
        var createdFields = Bookings.BookingFieldService.NewFields(entity.FieldAssignments);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent insert of the same name hit the unique index.
            await tx.RollbackAsync(ct);
            await using var check = await dbFactory.CreateDbContextAsync(ct);
            if (await IsDuplicateAsync(check, input, ct))
            {
                return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
            }

            throw;
        }

        await Bookings.BookingFieldService.RecordCreatedAsync(events, actor, createdFields);
        await RecordAsync(actor, input.Id == 0 ? EventTypes.Resources.GroupCreated : EventTypes.Resources.GroupChanged, entity);
        return new ResourceResult([], entity.Id);
    }

    /// <summary>Deletes a group. Rejected with the resource names while resources belong to it.</summary>
    public async Task<ResourceResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.ResourceGroups.FirstOrDefaultAsync(g => g.Id == id, ct) is not { } group)
        {
            return ResourceResult.Fail(ResourceIssueCodes.GroupNotFound);
        }

        if (await UsedByAsync(db, id, ct) is { Count: > 0 } used)
        {
            return InUse(group, used);
        }

        db.ResourceGroups.Remove(group);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A resource joined the group between the check and the delete; the restricting foreign key fired.
            await using var check = await dbFactory.CreateDbContextAsync(ct);
            if (await UsedByAsync(check, id, ct) is not { Count: > 0 } usedNow)
            {
                throw;
            }

            return InUse(group, usedNow);
        }

        await RecordAsync(actor, EventTypes.Resources.GroupDeleted, group);
        return new ResourceResult([]);
    }

    /// <summary>Error if a referenced role or schedule does not exist, otherwise null.</summary>
    private static async Task<ResourceResult?> MissingReferenceAsync(ApplicationDbContext db, ResourceGroup input, CancellationToken ct)
    {
        var roleIds = input.AccessRoles.Select(r => r.RoleId).Concat(input.RoleSchedules.Select(r => r.RoleId)).Distinct().ToList();
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownRole);
        }

        var scheduleIds = input.RoleSchedules.Select(r => r.ScheduleId).Append(input.DefaultScheduleId ?? 0).Distinct().ToList();
        if (await db.OpeningHoursSchedules.CountAsync(s => scheduleIds.Contains(s.Id), ct) != scheduleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownSchedule, ResourceFields.Schedule);
        }

        return null;
    }

    /// <summary>
    /// Names of resources of the group whose settings would become invalid with the new defaults, e.g. an own minimum duration that
    /// is no multiple of a new slot length, or option values off the new slot grid.
    /// </summary>
    private static async Task<List<string>> BrokenResourcesAsync(ApplicationDbContext db, ResourceGroup input, CancellationToken ct)
    {
        var resources = await db.Resources.AsNoTracking().IgnoreAutoIncludes()
            .Include(r => r.OwnAccessRoles).Include(r => r.OwnRoleSchedules)
            .Include(r => r.Options).ThenInclude(a => a.Option!).ThenInclude(o => o.Values)
            .Where(r => r.GroupId == input.Id)
            .AsSplitQuery()
            .ToListAsync(ct);
        var broken = new List<string>();
        foreach (var resource in resources.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            resource.Group = input;
            var issues = new List<ResourceIssue>();
            ResourceRules.ValidateSettings(resource.Applied(), resource.DefaultScheduleId, resource.AccessRoleIds.ToList(),
                resource.RoleSchedules.Select(x => (x.RoleId, x.ScheduleId)).ToList(), issues);
            var offGrid = resource.Options.Select(a => a.Option).OfType<ResourceOption>()
                .SelectMany(o => ResourceRules.ValuesOffGrid(o, resource.SlotMinutes));
            if (issues.Count > 0 || offGrid.Any())
            {
                broken.Add(resource.Name);
            }
        }

        return broken;
    }

    private static ResourceResult InUse(ResourceGroup group, List<string> resources) =>
        ResourceResult.Fail(ResourceIssueCodes.GroupInUse, ResourceFields.General, group.Name, string.Join(", ", resources));

    private static Task<List<string>> UsedByAsync(ApplicationDbContext db, int groupId, CancellationToken ct) =>
        db.Resources.Where(r => r.GroupId == groupId).OrderBy(r => r.Name).Select(r => r.Name).ToListAsync(ct);

    private static Task<bool> IsDuplicateAsync(ApplicationDbContext db, ResourceGroup input, CancellationToken ct) =>
        db.ResourceGroups.AnyAsync(g => g.NormalizedName == input.NormalizedName && g.Id != input.Id, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, ResourceGroup group) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.ResourceGroup, group.Id.ToString(CultureInfo.InvariantCulture), group.Name)));
}
