using Slotter.Bookables;

namespace Slotter.Components.Pages.Bookables;

/// <summary>Role schedule row of the settings editor.</summary>
public sealed class RoleScheduleRow
{
    public string RoleId { get; set; } = "";

    public int ScheduleId { get; set; }
}

/// <summary>
/// Booking settings edited in the group form (defaults) and the resource form (overrides): values, default schedule, role schedules
/// and access roles. <see cref="Overrides"/> is used only for resources.
/// </summary>
public sealed class SettingsModel
{
    public BookingSettings Values { get; set; } = new();

    /// <summary>0 = none selected.</summary>
    public int DefaultScheduleId { get; set; }

    public List<RoleScheduleRow> RoleSchedules { get; set; } = [];

    public IReadOnlyCollection<string> AccessRoles { get; set; } = [];

    public ResourceOverrides Overrides { get; set; }

    public bool IsOverridden(ResourceOverrides setting) => (Overrides & setting) == setting;

    public static SettingsModel From(ResourceGroup g) => new()
    {
        Values = g.Defaults.Copy(),
        DefaultScheduleId = g.DefaultScheduleId ?? 0,
        RoleSchedules = g.RoleSchedules.Select(r => new RoleScheduleRow { RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList(),
        AccessRoles = g.AccessRoles.Select(r => r.RoleId).ToList(),
    };

    public static SettingsModel From(Resource r) => new()
    {
        Values = r.Own.Copy(),
        DefaultScheduleId = r.OwnDefaultScheduleId ?? 0,
        RoleSchedules = r.OwnRoleSchedules.Select(x => new RoleScheduleRow { RoleId = x.RoleId, ScheduleId = x.ScheduleId }).ToList(),
        AccessRoles = r.OwnAccessRoles.Select(x => x.RoleId).ToList(),
        Overrides = r.Overrides & ResourceOverrides.All,
    };

    public void ApplyTo(ResourceGroup g)
    {
        g.Defaults = Values.Copy();
        g.DefaultScheduleId = DefaultScheduleId > 0 ? DefaultScheduleId : null;
        g.RoleSchedules = RoleSchedules.Select(r => new ResourceGroupRoleSchedule { RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList();
        g.AccessRoles = (Values.BookableByAll ? [] : AccessRoles).Select(id => new ResourceGroupRole { RoleId = id }).ToList();
    }

    public void ApplyTo(Resource r)
    {
        r.Own = Values.Copy();
        r.Overrides = Overrides;
        r.OwnDefaultScheduleId = DefaultScheduleId > 0 ? DefaultScheduleId : null;
        r.OwnRoleSchedules = RoleSchedules.Select(x => new ResourceRoleSchedule { RoleId = x.RoleId, ScheduleId = x.ScheduleId }).ToList();
        r.OwnAccessRoles = (Values.BookableByAll ? [] : AccessRoles).Select(id => new ResourceRole { RoleId = id }).ToList();
    }

    /// <summary>Turns an override on or off; turning it on starts with the values of <paramref name="group"/>.</summary>
    public void SetOverride(ResourceOverrides setting, bool on, ResourceGroup? group)
    {
        if (!on)
        {
            Overrides &= ~setting;
            return;
        }

        Overrides |= setting;
        if (group is null)
        {
            return;
        }

        var d = group.Defaults;
        switch (setting)
        {
            case ResourceOverrides.Price:
                (Values.Price, Values.PriceUnit) = (d.Price, d.PriceUnit);
                break;
            case ResourceOverrides.SlotLength:
                Values.SlotMinutes = d.SlotMinutes;
                break;
            case ResourceOverrides.MinDuration:
                Values.MinDurationMinutes = d.MinDurationMinutes;
                break;
            case ResourceOverrides.EndRule:
                Values.EndRule = d.EndRule;
                break;
            case ResourceOverrides.CancellationDeadline:
                Values.CancellationDeadlineMinutes = d.CancellationDeadlineMinutes;
                break;
            case ResourceOverrides.BookingHorizon:
                Values.BookingHorizonMinutes = d.BookingHorizonMinutes;
                break;
            case ResourceOverrides.Buffers:
                (Values.BufferBeforeMinutes, Values.BufferAfterMinutes) = (d.BufferBeforeMinutes, d.BufferAfterMinutes);
                break;
            case ResourceOverrides.Access:
                Values.BookableByAll = d.BookableByAll;
                AccessRoles = group.AccessRoles.Select(r => r.RoleId).ToList();
                break;
            case ResourceOverrides.Lending:
                (Values.Lendable, Values.LateFeeKind, Values.LateFee, Values.LateFeeUnit) = (d.Lendable, d.LateFeeKind, d.LateFee, d.LateFeeUnit);
                break;
            case ResourceOverrides.OpeningHours:
                DefaultScheduleId = group.DefaultScheduleId ?? 0;
                RoleSchedules = group.RoleSchedules.Select(r => new RoleScheduleRow { RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList();
                break;
        }
    }
}
