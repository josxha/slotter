using System.ComponentModel.DataAnnotations.Schema;
using Slotter.Bookings;
using Slotter.Localization;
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

/// <summary>How an option value's price combines with the resource price.</summary>
public enum PriceMode
{
    Adds,
    Replaces,
}

/// <summary>Unit of a price of a resource or an option value. A day is 24 hours.</summary>
public enum PriceUnit
{
    Hour,
    Day,
}

public enum ResourceRoleKind
{
    /// <summary>Holders have booking access: a booking may be made for them.</summary>
    Access,
}

/// <summary>A bookable resource (machine, room, introduction).</summary>
public class Resource : ITranslatable
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 2000;
    public const int MaxInstances = 100;
    public const int MinSlotMinutes = 5;
    public const int MaxSlotMinutes = 1440;
    public const int DefaultCancellationDeadlineMinutes = 1440;
    public const int MaxCancellationDeadlineMinutes = 525_600;
    public const int MaxBufferMinutes = 1440;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Trimmed, upper-case name for the unique index.</summary>
    public string NormalizedName { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Translations into languages other than the content language (see <see cref="ITranslatable"/>).</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    /// <summary>Price per <see cref="PriceUnit"/>.</summary>
    public decimal Price { get; set; }

    public PriceUnit PriceUnit { get; set; }

    /// <summary>Number of parallel bookings.</summary>
    public int Instances { get; set; } = 1;

    public int SlotMinutes { get; set; } = 30;

    /// <summary>Minimum booking duration in minutes. Null = one slot.</summary>
    public int? MinDurationMinutes { get; set; }

    /// <summary>Minutes kept free before each booking (setup). 0 = none.</summary>
    public int BufferBeforeMinutes { get; set; }

    /// <summary>Minutes kept free after each booking (cooling, cleaning). 0 = none.</summary>
    public int BufferAfterMinutes { get; set; }

    public int DefaultScheduleId { get; set; }

    public OpeningHoursSchedule? DefaultSchedule { get; set; }

    public EndRule EndRule { get; set; }

    /// <summary>Minutes before the start until which users may cancel their own bookings. Null = users cannot cancel.</summary>
    public int? CancellationDeadlineMinutes { get; set; } = DefaultCancellationDeadlineMinutes;

    /// <summary>Group for ordering and filtering. Null = no group.</summary>
    public int? GroupId { get; set; }

    public ResourceGroup? Group { get; set; }

    /// <summary>True: every signed-in user has booking access. False: only holders of <see cref="ResourceRoleKind.Access"/> roles.</summary>
    public bool BookableByAll { get; set; }

    public List<ResourceOptionAssignment> Options { get; set; } = [];

    public List<ResourceRole> Roles { get; set; } = [];

    public List<ResourceRoleSchedule> RoleSchedules { get; set; } = [];

    /// <summary>Options to create and assign (not required) when the resource is saved. Input only, not stored.</summary>
    [NotMapped]
    public List<NewResourceOption> NewOptions { get; set; } = [];

    /// <summary>Fields asked when booking this resource or as feedback, by <see cref="BookingFieldAssignment.Position"/>.</summary>
    public List<BookingFieldAssignment> FieldAssignments { get; set; } = [];

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public int EffectiveMinDurationMinutes => MinDurationMinutes ?? SlotMinutes;

    public IEnumerable<string> RoleIds(ResourceRoleKind kind) => Roles.Where(r => r.Kind == kind).Select(r => r.RoleId);

    /// <summary>Unsaved resource with all settings, options, roles and role schedules of this one, named <paramref name="name"/>.</summary>
    public Resource CopyAsNew(string name, Func<string, string>? renameTranslation = null) => new()
    {
        Name = name,
        Description = Description,
        Translations = Localized.CopyRenamed(Translations, renameTranslation ?? (n => n)),
        Price = Price,
        PriceUnit = PriceUnit,
        Instances = Instances,
        SlotMinutes = SlotMinutes,
        MinDurationMinutes = MinDurationMinutes,
        BufferBeforeMinutes = BufferBeforeMinutes,
        BufferAfterMinutes = BufferAfterMinutes,
        DefaultScheduleId = DefaultScheduleId,
        EndRule = EndRule,
        CancellationDeadlineMinutes = CancellationDeadlineMinutes,
        GroupId = GroupId,
        BookableByAll = BookableByAll,
        Options = Options.Select(o => new ResourceOptionAssignment { OptionId = o.OptionId, Required = o.Required }).ToList(),
        Roles = Roles.Select(r => new ResourceRole { RoleId = r.RoleId, Kind = r.Kind }).ToList(),
        RoleSchedules = RoleSchedules.Select(r => new ResourceRoleSchedule { RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList(),
        FieldAssignments = FieldAssignments.OrderBy(a => a.Position)
            .Select(a => new BookingFieldAssignment { FieldId = a.FieldId, Position = a.Position, Required = a.Required }).ToList(),
    };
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

/// <summary>Group of resources for ordering and filtering. Carries no permissions or settings.</summary>
public class ResourceGroup : ITranslatable
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 2000;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string NormalizedName { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Translations into languages other than the content language (see <see cref="ITranslatable"/>).</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    /// <summary>Fields of every resource of the group, asked before the resource's own fields.</summary>
    public List<BookingFieldAssignment> FieldAssignments { get; set; } = [];
}

/// <summary>A choice offered when booking (e.g. "Material"), reusable across resources.</summary>
public class ResourceOption : ITranslatable
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 2000;

    public int Id { get; set; }

    /// <summary>Internal name: unique, shown only in administration, not translated.</summary>
    public string Name { get; set; } = "";

    public string NormalizedName { get; set; } = "";

    /// <summary>Name shown to users; not unique. Null: <see cref="Name"/> is shown.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Name users see in the content language: <see cref="DisplayName"/>, else <see cref="Name"/>.</summary>
    public string ShownName => string.IsNullOrEmpty(DisplayName) ? Name : DisplayName;

    /// <summary>Translatable name is the shown name; translations hold the translated shown name.</summary>
    string ITranslatable.Name => ShownName;

    public string? Description { get; set; }

    /// <summary>Translations into languages other than the content language (see <see cref="ITranslatable"/>).</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    public List<ResourceOptionValue> Values { get; set; } = [];

    public bool HasReplacingValue => Values.Any(v => v.PriceMode == PriceMode.Replaces);

    /// <summary>A value sets booking rules (see <see cref="ResourceOptionValue.HasBookingRules"/>).</summary>
    public bool HasBookingRules => Values.Any(v => v.HasBookingRules);

    /// <summary>Unsaved option with copies of all values and their roles, named <paramref name="name"/>; shown name and translations stay.</summary>
    public ResourceOption CopyAsNew(string name) => new()
    {
        Name = name,
        DisplayName = DisplayName ?? Name,
        Description = Description,
        Translations = Localized.Copy(Translations),
        Values = Values.Select((v, i) => new ResourceOptionValue
        {
            Name = v.Name,
            Translations = Localized.Copy(v.Translations),
            Position = i,
            Price = v.Price,
            PriceUnit = v.PriceUnit,
            PriceMode = v.PriceMode,
            UsableByAll = v.UsableByAll,
            Roles = v.Roles.Select(r => new ResourceOptionValueRole { RoleId = r.RoleId }).ToList(),
            SlotMinutes = v.SlotMinutes,
            MinDurationMinutes = v.MinDurationMinutes,
            EndRule = v.EndRule,
        }).ToList(),
    };
}

/// <summary>An option entered in the resource form: name and value names. Values get the default price and are usable by all.</summary>
public sealed class NewResourceOption
{
    public string Name { get; set; } = "";

    public List<string> Values { get; set; } = [];

    /// <summary>Unsaved option with these names, their normalized names and default values.</summary>
    public ResourceOption ToOption() => new()
    {
        Name = Name,
        NormalizedName = Resource.Normalize(Name),
        Values = Values.Select((v, i) => new ResourceOptionValue { Name = v, NormalizedName = Resource.Normalize(v), Position = i }).ToList(),
    };
}

/// <summary>One value of an option (e.g. "PLA") with price and access.</summary>
public class ResourceOptionValue : ITranslatable
{
    public const int NameMaxLength = 100;

    public int Id { get; set; }

    public int OptionId { get; set; }

    public string Name { get; set; } = "";

    public string NormalizedName { get; set; } = "";

    /// <summary>Translations into languages other than the content language (see <see cref="ITranslatable"/>).</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    string? ITranslatable.Description => null;

    /// <summary>Order within the option; values with the same position keep their creation order (see <see cref="Compare"/>).</summary>
    public int Position { get; set; }

    /// <summary>Price per <see cref="PriceUnit"/>.</summary>
    public decimal Price { get; set; }

    public PriceUnit PriceUnit { get; set; }

    public PriceMode PriceMode { get; set; }

    /// <summary>Display order of values: by <see cref="Position"/>, then by id (creation order).</summary>
    public static int Compare(ResourceOptionValue a, ResourceOptionValue b) =>
        a.Position != b.Position ? a.Position.CompareTo(b.Position) : a.Id.CompareTo(b.Id);

    /// <summary>True: usable by everyone with access to the resource. False: only by holders of <see cref="Roles"/>.</summary>
    public bool UsableByAll { get; set; } = true;

    public List<ResourceOptionValueRole> Roles { get; set; } = [];

    /// <summary>Duration step of a booking with this value in minutes; start and end stay on the resource grid. Null = as the resource.</summary>
    public int? SlotMinutes { get; set; }

    /// <summary>Minimum duration of a booking with this value in minutes. Null = one slot of <see cref="SlotMinutes"/>, or as the resource.</summary>
    public int? MinDurationMinutes { get; set; }

    /// <summary>End rule of a booking with this value. Null = as the resource.</summary>
    public EndRule? EndRule { get; set; }

    /// <summary>The value sets a slot length, minimum duration or end rule; as an expression for queries.</summary>
    public static readonly System.Linq.Expressions.Expression<Func<ResourceOptionValue, bool>> HasBookingRulesExpression =
        v => v.SlotMinutes != null || v.MinDurationMinutes != null || v.EndRule != null;

    private static readonly Func<ResourceOptionValue, bool> HasBookingRulesCompiled = HasBookingRulesExpression.Compile();

    /// <summary>The value sets a slot length, minimum duration or end rule (see <see cref="HasBookingRulesExpression"/>).</summary>
    public bool HasBookingRules => HasBookingRulesCompiled(this);
}

public class ResourceOptionValueRole
{
    public int ValueId { get; set; }

    public string RoleId { get; set; } = "";
}

/// <summary>An option offered by a resource.</summary>
public class ResourceOptionAssignment
{
    public int ResourceId { get; set; }

    public int OptionId { get; set; }

    public ResourceOption? Option { get; set; }

    /// <summary>A value of the option must be selected when booking.</summary>
    public bool Required { get; set; }
}
