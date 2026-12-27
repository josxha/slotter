using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.OpeningHours;

namespace Slotter.Bookables;

/// <summary>
/// Turns resources stored before groups held booking defaults (<see cref="ResourceOverrides.Unmigrated"/>, from the migration or an
/// older backup) into group defaults and overrides without changing what applies to them:
/// <list type="number">
/// <item>Resources without group go into a new group "Other".</item>
/// <item>A group without default schedule takes, per setting, the value most of these resources use (ties: first resource by name).
/// Opening hours compare default and role schedules together, access compares "all" or the role set.</item>
/// <item>Each resource overrides the settings in which it differs from its group.</item>
/// <item>A group still without default schedule takes the first schedule by name; without any schedule, a new schedule "Default".</item>
/// </list>
/// </summary>
public static class ResourceSettingsUpgrade
{
    public const string OtherGroupName = "Other";
    public const string DefaultScheduleName = "Default";

    /// <summary>Runs the upgrade if any resource or group needs it; returns whether something changed.</summary>
    public static async Task<bool> RunAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        var legacy = await db.Resources.IgnoreAutoIncludes()
            .Include(r => r.OwnAccessRoles).Include(r => r.OwnRoleSchedules)
            .Where(r => r.Overrides == ResourceOverrides.Unmigrated)
            .AsSplitQuery()
            .ToListAsync(ct);
        var groups = await db.ResourceGroups.ToListAsync(ct);
        if (legacy.Count == 0 && groups.All(g => g.DefaultScheduleId is not null))
        {
            return false;
        }

        legacy = legacy.OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        if (legacy.Any(r => r.GroupId is null))
        {
            var other = new ResourceGroup { Name = UniqueName(groups), Description = null };
            other.NormalizedName = Resource.Normalize(other.Name);
            db.ResourceGroups.Add(other);
            groups.Add(other);
            foreach (var resource in legacy.Where(r => r.GroupId is null))
            {
                resource.Group = other;
            }
        }

        foreach (var resource in legacy.Where(r => r.Group is null))
        {
            resource.Group = groups.Single(g => g.Id == resource.GroupId);
        }

        foreach (var group in groups.Where(g => g.DefaultScheduleId is null))
        {
            var members = legacy.Where(r => r.Group == group).ToList();
            if (members.Count > 0)
            {
                SetDefaults(group, members);
            }
        }

        var fallback = groups.Any(g => g.DefaultScheduleId is null) ? await FallbackScheduleAsync(db, ct) : null;
        foreach (var group in groups.Where(g => g.DefaultScheduleId is null))
        {
            group.DefaultSchedule = fallback;
        }

        foreach (var resource in legacy)
        {
            resource.Overrides = Differences(resource, resource.Group!);
            resource.ClearInherited();
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    private static string UniqueName(List<ResourceGroup> groups)
    {
        var used = groups.Select(g => g.NormalizedName).ToHashSet();
        var name = OtherGroupName;
        for (var i = 2; used.Contains(Resource.Normalize(name)); i++)
        {
            name = $"{OtherGroupName} ({i})";
        }

        return name;
    }

    private static async Task<OpeningHoursSchedule> FallbackScheduleAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var schedules = await db.OpeningHoursSchedules.ToListAsync(ct);
        if (schedules.OrderBy(s => s.Name, StringComparer.Ordinal).FirstOrDefault() is { } first)
        {
            return first;
        }

        var schedule = new OpeningHoursSchedule { Name = DefaultScheduleName, NormalizedName = Resource.Normalize(DefaultScheduleName) };
        db.OpeningHoursSchedules.Add(schedule);
        return schedule;
    }

    /// <summary>The most used value of <paramref name="key"/>; on a tie the value of the first resource.</summary>
    private static Resource Most<TKey>(List<Resource> members, Func<Resource, TKey> key) where TKey : notnull =>
        members.GroupBy(key).OrderByDescending(g => g.Count()).First().First();

    private static void SetDefaults(ResourceGroup group, List<Resource> members)
    {
        var d = group.Defaults;
        var price = Most(members, r => (r.Own.Price, r.Own.PriceUnit));
        (d.Price, d.PriceUnit) = (price.Own.Price, price.Own.PriceUnit);
        d.SlotMinutes = Most(members, r => r.Own.SlotMinutes).Own.SlotMinutes;
        d.MinDurationMinutes = Most(members, r => r.Own.MinDurationMinutes ?? -1).Own.MinDurationMinutes;
        d.EndRule = Most(members, r => r.Own.EndRule).Own.EndRule;
        d.CancellationDeadlineMinutes = Most(members, r => r.Own.CancellationDeadlineMinutes ?? -1).Own.CancellationDeadlineMinutes;
        var buffers = Most(members, r => (r.Own.BufferBeforeMinutes, r.Own.BufferAfterMinutes));
        (d.BufferBeforeMinutes, d.BufferAfterMinutes) = (buffers.Own.BufferBeforeMinutes, buffers.Own.BufferAfterMinutes);

        var access = Most(members, AccessKey);
        d.BookableByAll = access.Own.BookableByAll;
        group.AccessRoles = d.BookableByAll ? [] : access.OwnAccessRoles.Select(r => new ResourceGroupRole { RoleId = r.RoleId }).ToList();

        var hours = Most(members, HoursKey);
        group.DefaultScheduleId = hours.OwnDefaultScheduleId;
        group.RoleSchedules = hours.OwnRoleSchedules.Select(r => new ResourceGroupRoleSchedule { RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList();
    }

    private static string AccessKey(Resource r) =>
        r.Own.BookableByAll ? "*" : string.Join(",", r.OwnAccessRoles.Select(x => x.RoleId).Order(StringComparer.Ordinal));

    private static string HoursKey(Resource r) =>
        r.OwnDefaultScheduleId + ";" + string.Join(",", r.OwnRoleSchedules.Select(x => x.RoleId + "=" + x.ScheduleId).Order(StringComparer.Ordinal));

    private static ResourceOverrides Differences(Resource r, ResourceGroup g)
    {
        var o = r.Own;
        var d = g.Defaults;
        var result = ResourceOverrides.None;
        if ((o.Price, o.PriceUnit) != (d.Price, d.PriceUnit))
        {
            result |= ResourceOverrides.Price;
        }

        if (o.SlotMinutes != d.SlotMinutes)
        {
            result |= ResourceOverrides.SlotLength;
        }

        if (o.MinDurationMinutes != d.MinDurationMinutes)
        {
            result |= ResourceOverrides.MinDuration;
        }

        if (o.EndRule != d.EndRule)
        {
            result |= ResourceOverrides.EndRule;
        }

        if (o.CancellationDeadlineMinutes != d.CancellationDeadlineMinutes)
        {
            result |= ResourceOverrides.CancellationDeadline;
        }

        if ((o.BufferBeforeMinutes, o.BufferAfterMinutes) != (d.BufferBeforeMinutes, d.BufferAfterMinutes))
        {
            result |= ResourceOverrides.Buffers;
        }

        var groupAccess = d.BookableByAll ? "*" : string.Join(",", g.AccessRoles.Select(x => x.RoleId).Order(StringComparer.Ordinal));
        if (AccessKey(r) != groupAccess)
        {
            result |= ResourceOverrides.Access;
        }

        var groupHours = g.DefaultScheduleId + ";" +
                         string.Join(",", g.RoleSchedules.Select(x => x.RoleId + "=" + x.ScheduleId).Order(StringComparer.Ordinal));
        if (HoursKey(r) != groupHours)
        {
            result |= ResourceOverrides.OpeningHours;
        }

        return result;
    }
}
