using Slotter.Localization;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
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
    int? GroupId,
    string? Group,
    decimal Price,
    PriceUnit PriceUnit,
    int Instances,
    string DefaultSchedule,
    bool BookableByAll,
    IReadOnlyList<string> AccessRoles,
    IReadOnlyList<NamedItem<int>>? NamedInstances = null)
{
    /// <summary>Named instances by position; empty for a resource with one instance.</summary>
    public IReadOnlyList<NamedItem<int>> InstanceNames => NamedInstances ?? [];
}

public sealed record NamedItem<TId>(TId Id, string Name);

/// <summary>
/// Manages resources and runs the booking rule check. Pages guard access with <see cref="Permissions.ManageResources"/>;
/// changes are recorded in the event log.
/// </summary>
public sealed class ResourceService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissionStore,
    OpeningHoursService openingHours,
    IEventRecorder events,
    IOptions<Configuration.AppOptions> app,
    Bookings.LocalClock clock)
{
    /// <summary>All resources sorted by group name, then by name, with the settings that apply.</summary>
    public async Task<List<ResourceSummary>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resources = await db.Resources.AsNoTracking().Include(r => r.NamedInstances).AsSplitQuery().ToListAsync(ct);
        var schedules = await db.OpeningHoursSchedules.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name ?? "", ct);
        return resources
            .Select(r => new ResourceSummary(r.Id, r.LocalName(), r.GroupId, r.Group?.LocalName(), r.Price, r.PriceUnit, r.Instances,
                schedules.GetValueOrDefault(r.DefaultScheduleId, ""), r.BookableByAll,
                r.BookableByAll ? [] : r.AccessRoleIds.Select(id => roles.GetValueOrDefault(id, "")).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
                r.NamedInstances.OrderBy(i => i.Position).Select(i => new NamedItem<int>(i.Id, i.Name)).ToList()))
            .OrderBy(r => r.Group is null)
            .ThenBy(r => r.Group, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>One resource with option assignments (options, values, value roles), own roles and role schedules and its group, or null.</summary>
    public async Task<Resource?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resource = await db.Resources.AsNoTracking()
            .Include(r => r.Options).ThenInclude(a => a.Option!).ThenInclude(o => o.Values).ThenInclude(v => v.Roles)
            .Include(r => r.FieldAssignments).ThenInclude(a => a.Field)
            .Include(r => r.Group!).ThenInclude(g => g.FieldAssignments).ThenInclude(a => a.Field)
            .Include(r => r.NamedInstances)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == id, ct);
        if (resource is not null)
        {
            resource.NamedInstances.Sort((a, b) => a.Position.CompareTo(b.Position));
            resource.FieldAssignments.Sort((a, b) => a.Position.CompareTo(b.Position));
            resource.Group?.FieldAssignments.Sort((a, b) => a.Position.CompareTo(b.Position));
            resource.Options = resource.Options.OrderBy(a => a.Option?.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var option in resource.Options.Select(a => a.Option).OfType<ResourceOption>())
            {
                option.Values.Sort(ResourceOptionValue.Compare);
            }
        }

        return resource;
    }

    /// <summary>A group with its booking defaults, access roles and role schedules, or null.</summary>
    public async Task<ResourceGroup?> GetGroupAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.ResourceGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id, ct);
    }

    /// <summary>Roles for the selection lists, sorted by name.</summary>
    public async Task<List<NamedItem<string>>> GetRolesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking().Select(r => new NamedItem<string>(r.Id, r.Name ?? "")).ToListAsync(ct);
        return roles.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Groups for the selection lists, sorted by name.</summary>
    public async Task<List<NamedItem<int>>> GetGroupsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var groups = (await db.ResourceGroups.AsNoTracking().Select(g => new { g.Id, g.Name, g.Translations }).ToListAsync(ct))
            .Select(g => new NamedItem<int>(g.Id, Localized.LocalName(g.Name, g.Translations))).ToList();
        return groups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Options for the selection lists, sorted by name.</summary>
    public async Task<List<NamedItem<int>>> GetOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        // Administration shows the internal name of options.
        var options = await db.ResourceOptions.AsNoTracking().Select(o => new NamedItem<int>(o.Id, o.Name)).ToListAsync(ct);
        return options.OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Opening hours schedules for the selection lists, sorted by name.</summary>
    public async Task<List<NamedItem<int>>> GetSchedulesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var schedules = await db.OpeningHoursSchedules.AsNoTracking().Select(s => new NamedItem<int>(s.Id, s.Name)).ToListAsync(ct);
        return schedules.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// Creates (<see cref="Resource.Id"/> = 0) or updates a resource; child collections are replaced. <see cref="Resource.NewOptions"/>
    /// are created and assigned in the same transaction.
    /// </summary>
    public async Task<ResourceResult> SaveAsync(ClaimsPrincipal actor, Resource input, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        // Checks and the save run in one transaction; the write lock (WriteLock) serializes writers. The group is read inside it, so
        // validation sees the group as it is saved and a concurrent group save sees this resource.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        input.Group = input.GroupId is { } groupId ? await db.ResourceGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId, ct) : null;
        if (input.GroupId is not null && input.Group is null)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownGroup, ResourceFields.Group);
        }

        var issues = ResourceRules.NormalizeAndValidate(input);
        issues.AddRange(ResourceFields.NormalizeTranslations(input.Translations, t => input.Translations = t, app.Value.ContentLanguage,
            Resource.NameMaxLength, Resource.DescriptionMaxLength));
        if (issues.Count > 0)
        {
            return new ResourceResult(issues);
        }

        if (await db.Resources.AnyAsync(r => r.NormalizedName == input.NormalizedName && r.Id != input.Id, ct))
        {
            return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
        }

        var others = await db.Resources.AsNoTracking().Where(r => r.Id != input.Id)
            .Select(r => new Resource { Name = r.Name, Translations = r.Translations }).ToListAsync(ct);
        if (ResourceFields.DuplicateTranslation(input, others, app.Value.ContentLanguage) is { } duplicate)
        {
            return new ResourceResult([duplicate]);
        }

        if (await MissingReferenceAsync(db, input, ct) is { } missing)
        {
            return missing;
        }

        if (await NewOptionDuplicateAsync(db, input, ct) is { } duplicateOption)
        {
            return duplicateOption;
        }

        if (await Bookings.BookingFieldService.CheckAssignmentsAsync(db, input.FieldAssignments, ct) is { } missingField)
        {
            return missingField;
        }

        var optionIds = input.Options.Select(o => o.OptionId).ToList();
        var assigned = await db.ResourceOptions.AsNoTracking().Include(o => o.Values)
            .Where(o => optionIds.Contains(o.Id)).ToListAsync(ct);
        if (ResourceRules.ShownNameConflict([.. assigned, .. input.NewOptions.Select(n => n.ToOption())]) is { } shown)
        {
            return ResourceResult.Fail(ResourceIssueCodes.OptionShownNameDuplicate, ResourceFields.Options, shown.Name, shown.Language);
        }

        if (ResourceRules.ReplacingOptionsConflict(assigned) is { Count: > 0 } conflict)
        {
            return ResourceResult.Fail(ResourceIssueCodes.ReplacingOptionsConflict, ResourceFields.Options, string.Join(", ", conflict));
        }

        if (ResourceRules.BookingRuleOptionsConflict(assigned) is { Count: > 0 } rulesConflict)
        {
            return ResourceResult.Fail(ResourceIssueCodes.BookingRuleOptionsConflict, ResourceFields.Options, string.Join(", ", rulesConflict));
        }

        if (assigned.SelectMany(o => ResourceRules.ValuesOffGrid(o, input.SlotMinutes)).ToList() is { Count: > 0 } offGrid)
        {
            return ResourceResult.Fail(ResourceIssueCodes.ValueSlotNotMultiple, ResourceFields.Options, string.Join(", ", offGrid),
                TimeSpan.FromMinutes(input.SlotMinutes));
        }

        Resource entity;
        if (input.Id == 0)
        {
            entity = new Resource();
            db.Resources.Add(entity);
        }
        else
        {
            // Without the group: its navigation would contradict a changed GroupId.
            var existing = await db.Resources.IgnoreAutoIncludes()
                .Include(r => r.Options)
                .Include(r => r.OwnAccessRoles)
                .Include(r => r.OwnRoleSchedules)
                .Include(r => r.FieldAssignments)
                .Include(r => r.NamedInstances)
                .AsSplitQuery()
                .FirstOrDefaultAsync(r => r.Id == input.Id, ct);
            if (existing is null)
            {
                return ResourceResult.Fail(ResourceIssueCodes.ResourceNotFound);
            }

            entity = existing;
            if (await BlockedInstanceRemovedAsync(db, input, existing, ct) is { } blockedIssue)
            {
                return blockedIssue;
            }
        }

        Copy(input, entity);
        db.BookingFieldAssignments.RemoveRange(Bookings.BookingFieldSync.Apply(input.FieldAssignments, entity.FieldAssignments));
        var createdFields = Bookings.BookingFieldService.NewFields(entity.FieldAssignments);
        // ResourceRules has trimmed and validated the new options.
        var created = input.NewOptions.Select(n => n.ToOption()).ToList();
        foreach (var option in created)
        {
            entity.Options.Add(new ResourceOptionAssignment { Option = option });
        }

        try
        {
            // Saves in steps when instances are removed or renamed; all steps run in the transaction.
            await SyncInstancesAsync(db, input, entity, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync(ct);
            // A concurrent insert of the same name or a concurrent delete of a role, schedule, group or option hit a constraint.
            await using var check = await dbFactory.CreateDbContextAsync(ct);
            if (await check.Resources.AnyAsync(r => r.NormalizedName == input.NormalizedName && r.Id != input.Id, ct))
            {
                return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
            }

            if (await MissingReferenceAsync(check, input, ct) is { } missingNow)
            {
                return missingNow;
            }

            if (await NewOptionDuplicateAsync(check, input, ct) is { } duplicateNow)
            {
                return duplicateNow;
            }

            throw;
        }

        foreach (var option in created)
        {
            await events.RecordAsync(ResourceOptionService.OptionEvent(actor, EventTypes.Resources.OptionCreated, option));
        }

        await Bookings.BookingFieldService.RecordCreatedAsync(events, actor, createdFields);
        await RecordAsync(actor, input.Id == 0 ? EventTypes.Resources.Created : EventTypes.Resources.Changed, entity);
        return new ResourceResult([], entity.Id);
    }

    /// <summary>
    /// Deletes a resource with its option assignments, role assignments, role schedules, booking items and blocked time rows, every
    /// booking and every blocked time that has no other resource. Blocked times of events are not recorded; their event records the
    /// change. Options remain. <paramref name="beforeDelete"/> runs in the same transaction before anything
    /// is deleted; changes it tracks on the context are saved with the deletion.
    /// </summary>
    public async Task<ResourceResult> DeleteAsync(ClaimsPrincipal actor, int id, Func<ApplicationDbContext, Task>? beforeDelete = null,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var resource = await db.Resources.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (resource is null)
        {
            return ResourceResult.Fail(ResourceIssueCodes.ResourceNotFound);
        }

        if (beforeDelete is not null)
        {
            await beforeDelete(db);
        }

        await db.Bookings
            .Where(b => b.ResourceId == id)
            .ExecuteDeleteAsync(ct);
        var blocked = await db.BlockedTimes.AsNoTracking()
            .Include(b => b.Resources).ThenInclude(r => r.Resource)
            .Where(b => b.Resources.Any(r => r.ResourceId == id) && b.EventId == null)
            .ToListAsync(ct);
        db.Resources.Remove(resource);
        await db.SaveChangesAsync(ct);

        // The resource rows of blocked times go by cascade; a blocked time without resources is pointless.
        await db.BlockedTimes.Where(b => !b.Resources.Any()).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Resources.Deleted, resource);
        foreach (var blockedTime in blocked)
        {
            var before = BlockedTimeSnapshot.Of(blockedTime);
            var after = BlockedTimeSnapshot.Of(blockedTime, blockedTime.Resources.Where(r => r.ResourceId != id).Select(r => r.Resource!.Name));
            await (after.Resources.Count == 0
                ? BlockedTimeEvents.RecordAsync(events, actor, EventTypes.Resources.BlockedTimeDeleted, blockedTime.Id, before, null, ct)
                : BlockedTimeEvents.RecordAsync(events, actor, EventTypes.Resources.BlockedTimeChanged, blockedTime.Id, after,
                    BlockedTimeSnapshot.Changes(before, after), ct));
        }

        return new ResourceResult([]);
    }

    /// <summary>Number of bookings (any state) of the resource.</summary>
    public async Task<int> CountBookingsAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Bookings.CountAsync(b => b.ResourceId == id, ct);
    }

    /// <summary>
    /// Booking rule check for <paramref name="bookingUserId"/> booking for <paramref name="targetUserId"/>.
    /// Roles and permissions are read from the database on every call, so changes apply immediately.
    /// Null if the resource does not exist; only <see cref="BookingViolation.UserNotFound"/> if a user does not exist.
    /// </summary>
    public async Task<List<BookingIssue>?> CheckBookingAsync(
        string bookingUserId, string targetUserId, int resourceId, DateTime start, DateTime end, IReadOnlyCollection<int> valueIds,
        CancellationToken ct = default)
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
            return [new BookingIssue(BookingViolation.UserNotFound)];
        }

        var booker = await PartyAsync(db, bookingUserId, includePermissions: true, ct);
        var target = bookingUserId == targetUserId ? booker : await PartyAsync(db, targetUserId, includePermissions: false, ct);

        var ids = BookingRules.ApplicableScheduleIds(resource, target);
        var schedules = new Dictionary<int, OpeningHoursSchedule>();
        foreach (var scheduleId in ids)
        {
            if (await openingHours.GetAsync(scheduleId, ct) is { } schedule)
            {
                schedules[scheduleId] = schedule;
            }
        }

        return BookingRules.Check(resource, booker, target, start, end, valueIds, schedules);
    }

    /// <summary>Roles, administrator flag and booking permissions of a user.</summary>
    public async Task<BookingParty> GetPartyAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await PartyAsync(db, userId, includePermissions: true, ct);
    }

    /// <summary>Roles and flags of a user. Booking permissions are only queried for the booking user.</summary>
    private async Task<BookingParty> PartyAsync(ApplicationDbContext db, string userId, bool includePermissions, CancellationToken ct)
    {
        var roleIds = await db.RoleIdsOfAsync(userId, ct);
        var isAdministrator = await permissionStore.IsAdministratorAsync(userId, ct);
        if (!includePermissions || isAdministrator)
        {
            return new BookingParty(userId, roleIds, isAdministrator);
        }

        return new BookingParty(
            userId,
            roleIds,
            isAdministrator,
            MayBookSelf: await permissionStore.HasPermissionAsync(userId, Permissions.BookResources, ct),
            MayBookForOthers: await permissionStore.HasPermissionAsync(userId, Permissions.BookForOthers, ct),
            MayBookWithoutAccess: await permissionStore.HasPermissionAsync(userId, Permissions.BookWithoutAccess, ct),
            MayIgnoreBuffers: await permissionStore.HasPermissionAsync(userId, Permissions.IgnoreBufferTimes, ct),
            MayIgnoreMinimumDuration: await permissionStore.HasPermissionAsync(userId, Permissions.IgnoreMinimumDuration, ct));
    }

    /// <summary>Error if a referenced role, schedule, group or option does not exist, otherwise null.</summary>
    private static async Task<ResourceResult?> MissingReferenceAsync(ApplicationDbContext db, Resource input, CancellationToken ct)
    {
        var roleIds = input.OwnAccessRoles.Select(r => r.RoleId).Concat(input.OwnRoleSchedules.Select(r => r.RoleId)).Distinct().ToList();
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownRole);
        }

        var scheduleIds = input.OwnRoleSchedules.Select(r => r.ScheduleId)
            .Concat(input.OwnDefaultScheduleId is { } own ? [own] : []).Distinct().ToList();
        if (await db.OpeningHoursSchedules.CountAsync(s => scheduleIds.Contains(s.Id), ct) != scheduleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownSchedule, ResourceFields.Schedule);
        }

        if (input.GroupId is { } groupId && !await db.ResourceGroups.AnyAsync(g => g.Id == groupId, ct))
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownGroup, ResourceFields.Group);
        }

        var optionIds = input.Options.Select(o => o.OptionId).Distinct().ToList();
        if (await db.ResourceOptions.CountAsync(o => optionIds.Contains(o.Id), ct) != optionIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownOption, ResourceFields.Options);
        }

        return null;
    }

    /// <summary>Error at the row of the first new option whose name an option already has, otherwise null.</summary>
    private static async Task<ResourceResult?> NewOptionDuplicateAsync(ApplicationDbContext db, Resource input, CancellationToken ct)
    {
        if (input.NewOptions.Count == 0)
        {
            return null;
        }

        var names = input.NewOptions.Select(o => Resource.Normalize(o.Name)).ToList();
        var used = (await db.ResourceOptions.Where(o => names.Contains(o.NormalizedName)).Select(o => o.NormalizedName).ToListAsync(ct)).ToHashSet();
        var index = names.FindIndex(used.Contains);
        return index < 0 ? null : ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.NewOption(index), input.NewOptions[index].Name);
    }

    /// <summary>
    /// Error at the first instance of <paramref name="existing"/> that <paramref name="input"/> removes while a block that has not ended
    /// selects it, otherwise null. Instances keep their id in the input; one without a matching id is removed.
    /// </summary>
    private async Task<ResourceResult?> BlockedInstanceRemovedAsync(ApplicationDbContext db, Resource input, Resource existing, CancellationToken ct)
    {
        var kept = input.NamedInstances.Select(i => i.Id).Where(id => id != 0).ToHashSet();
        var removed = existing.NamedInstances.Where(i => !kept.Contains(i.Id)).Select(i => i.Id).ToList();
        if (removed.Count == 0)
        {
            return null;
        }

        var now = clock.Now;
        var blocking = await db.BlockedTimeInstances.AsNoTracking()
            .Where(i => i.InstanceId != null && removed.Contains(i.InstanceId.Value))
            .Join(db.BlockedTimes.IgnoreAutoIncludes().Where(b => b.End == null || b.End > now), i => i.BlockedTimeId, b => b.Id,
                (i, b) => new { i.InstanceName, b.Reason, b.Start, b.End })
            .OrderBy(x => x.Start)
            .FirstOrDefaultAsync(ct);
        return blocking is null
            ? null
            : ResourceResult.Fail(ResourceIssueCodes.InstanceBlocked, ResourceFields.Instances, blocking.InstanceName, blocking.Reason,
                new PeriodArg(blocking.Start, blocking.End));
    }

    /// <summary>
    /// Brings the instances of <paramref name="entity"/> in line with <paramref name="input"/>, keeping ids, and updates the instance
    /// names stored with selected instances of blocks. Renames go through a temporary name first, so swapped names do not hit the
    /// unique index.
    /// </summary>
    private static async Task SyncInstancesAsync(ApplicationDbContext db, Resource input, Resource entity, CancellationToken ct)
    {
        var wanted = input.NamedInstances;
        var renamed = new List<ResourceInstance>();
        entity.NamedInstances.RemoveAll(e => wanted.All(w => w.Id != e.Id));
        foreach (var w in wanted)
        {
            var target = w.Id == 0 ? null : entity.NamedInstances.FirstOrDefault(e => e.Id == w.Id);
            if (target is null)
            {
                entity.NamedInstances.Add(new ResourceInstance { Name = w.Name, NormalizedName = w.NormalizedName, Position = w.Position });
                continue;
            }

            target.Position = w.Position;
            if (target.Name != w.Name)
            {
                renamed.Add(target);
            }
        }

        if (renamed.Count == 0 && entity.Id != 0)
        {
            // New rows may reuse names of removed ones; deletes must reach the database first.
            await db.SaveChangesAsync(ct);
            return;
        }

        foreach (var instance in renamed)
        {
            instance.NormalizedName = $"\u0001{instance.Id}";
        }

        if (entity.Id != 0)
        {
            await db.SaveChangesAsync(ct);
        }

        foreach (var instance in renamed)
        {
            var w = wanted.First(x => x.Id == instance.Id);
            instance.Name = w.Name;
            instance.NormalizedName = w.NormalizedName;
            await db.BlockedTimeInstances.Where(b => b.InstanceId == instance.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(b => b.InstanceName, w.Name), ct);
        }
    }

    private static void Copy(Resource from, Resource to)
    {
        to.Name = from.Name;
        to.NormalizedName = from.NormalizedName;
        to.Description = from.Description;
        to.Translations = from.Translations;
        to.Instances = from.Instances;
        to.GroupId = from.GroupId;
        to.Overrides = from.Overrides & ResourceOverrides.All;
        to.Own = from.Own.Copy();
        to.OwnDefaultScheduleId = from.OwnDefaultScheduleId;

        to.Options.RemoveAll(x => from.Options.All(o => o.OptionId != x.OptionId));
        foreach (var o in from.Options)
        {
            var target = to.Options.FirstOrDefault(x => x.OptionId == o.OptionId);
            if (target is null)
            {
                to.Options.Add(new ResourceOptionAssignment { OptionId = o.OptionId, Required = o.Required });
            }
            else
            {
                target.Required = o.Required;
            }
        }

        // Sync instead of replace: a removed and re-added row with the same key would conflict in the change tracker.
        to.OwnAccessRoles.RemoveAll(x => from.OwnAccessRoles.All(r => r.RoleId != x.RoleId));
        to.OwnAccessRoles.AddRange(from.OwnAccessRoles
            .Where(r => to.OwnAccessRoles.All(x => x.RoleId != r.RoleId))
            .Select(r => new ResourceRole { RoleId = r.RoleId })
            .ToList());
        to.OwnRoleSchedules.RemoveAll(x => from.OwnRoleSchedules.All(r => r.RoleId != x.RoleId));
        foreach (var rs in from.OwnRoleSchedules)
        {
            var target = to.OwnRoleSchedules.FirstOrDefault(x => x.RoleId == rs.RoleId);
            if (target is null)
            {
                to.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = rs.RoleId, ScheduleId = rs.ScheduleId });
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
