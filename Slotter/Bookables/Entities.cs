using Slotter.OpeningHours;

namespace Slotter.Bookables;

/// <summary>How the end of a booking relates to the opening hours.</summary>
public enum EndRule
{
    /// <summary>The whole booking lies inside one applicable schedule.</summary>
    WithinOpeningHours,

    /// <summary>Only the start lies in an open window (e.g. a 3D printer runs past closing).</summary>
    EndMayExceed,

    /// <summary>Start and end lie in open windows of the same schedule; closed time between is allowed (loans).</summary>
    EndInLaterOpening,
}

public enum MaterialPriceMode
{
    Adds,
    Replaces,
}

public enum ResourceRoleKind
{
    /// <summary>Holders have booking access: a booking may be made for them.</summary>
    Access,

    /// <summary>Holders may book themselves (booking access still required).</summary>
    SelfBooking,
}

/// <summary>A bookable resource (machine, room, introduction).</summary>
public class Resource
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 2000;
    public const int MaxInstances = 100;
    public const int MinSlotMinutes = 5;
    public const int MaxSlotMinutes = 240;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Trimmed, upper-case name for the unique index.</summary>
    public string NormalizedName { get; set; } = "";

    public string? Description { get; set; }

    public decimal PricePerHour { get; set; }

    /// <summary>Number of parallel bookings.</summary>
    public int Instances { get; set; } = 1;

    public int SlotMinutes { get; set; } = 30;

    /// <summary>Minimum booking duration in minutes. Null = one slot.</summary>
    public int? MinDurationMinutes { get; set; }

    public int DefaultScheduleId { get; set; }

    public OpeningHoursSchedule? DefaultSchedule { get; set; }

    public EndRule EndRule { get; set; }

    /// <summary>True: every signed-in user has booking access. False: only holders of <see cref="ResourceRoleKind.Access"/> roles.</summary>
    public bool BookableByAll { get; set; }

    /// <summary>True: everyone with booking access may book themselves. False: only holders of <see cref="ResourceRoleKind.SelfBooking"/> roles.</summary>
    public bool SelfBookingEveryone { get; set; }

    public bool MaterialRequired { get; set; }

    public List<ResourceMaterial> Materials { get; set; } = [];

    public List<ResourceRole> Roles { get; set; } = [];

    public List<ResourceRoleSchedule> RoleSchedules { get; set; } = [];

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public int EffectiveMinDurationMinutes => MinDurationMinutes ?? SlotMinutes;

    public IEnumerable<string> RoleIds(ResourceRoleKind kind) => Roles.Where(r => r.Kind == kind).Select(r => r.RoleId);
}

public class ResourceMaterial
{
    public const int NameMaxLength = 100;

    public int Id { get; set; }

    public int ResourceId { get; set; }

    public string Name { get; set; } = "";

    public string NormalizedName { get; set; } = "";

    public decimal PricePerHour { get; set; }

    public MaterialPriceMode PriceMode { get; set; }
}

public class ResourceRole
{
    public int ResourceId { get; set; }

    public string RoleId { get; set; } = "";

    public ResourceRoleKind Kind { get; set; }
}

/// <summary>Schedule that applies to holders of a role in addition to the default schedule.</summary>
public class ResourceRoleSchedule
{
    public int ResourceId { get; set; }

    public string RoleId { get; set; } = "";

    public int ScheduleId { get; set; }
}
