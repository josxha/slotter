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

/// <summary>Unit of a price of a resource or an option value. A day is 24 hours, a week 7 days.</summary>
public enum PriceUnit
{
    Hour,
    Day,
    Week,
}

/// <summary>Settings of a resource that a group sets as default (see <see cref="ResourceOverrides"/>).</summary>
[Flags]
public enum ResourceOverrides
{
    None = 0,
    Price = 1,
    SlotLength = 2,
    MinDuration = 4,
    EndRule = 8,
    CancellationDeadline = 16,

    /// <summary>Buffer before and after together.</summary>
    Buffers = 32,

    /// <summary>Bookable by all or the access roles.</summary>
    Access = 64,

    /// <summary>Default schedule and role schedules together.</summary>
    OpeningHours = 128,

    /// <summary>How far ahead a booking may start.</summary>
    BookingHorizon = 256,

    /// <summary>Lendable and late fee together.</summary>
    Lending = 512,

    All = Price | SlotLength | MinDuration | EndRule | CancellationDeadline | Buffers | Access | OpeningHours | BookingHorizon | Lending,

    /// <summary>
    /// Marks rows stored before group defaults existed (migration or older backup); <see cref="ResourceSettingsUpgrade"/> replaces it.
    /// All bits are set, so such a resource keeps its own settings until then.
    /// </summary>
    Unmigrated = -1,
}

/// <summary>How a late fee of an overdue loan is computed (spec lending, "Late fee settings").</summary>
public enum LateFeeKind
{
    None,

    /// <summary><see cref="BookingSettings.LateFee"/> per started <see cref="BookingSettings.LateFeeUnit"/>.</summary>
    Amount,

    /// <summary><see cref="BookingSettings.LateFee"/> times the loan price of the overdue time.</summary>
    Factor,
}

/// <summary>Booking settings a group holds as defaults and a resource holds for the settings it overrides.</summary>
public class BookingSettings
{
    /// <summary>Price per <see cref="PriceUnit"/>.</summary>
    public decimal Price { get; set; }

    public PriceUnit PriceUnit { get; set; }

    public int SlotMinutes { get; set; } = 30;

    /// <summary>Minimum booking duration in minutes. Null = one slot.</summary>
    public int? MinDurationMinutes { get; set; }

    public EndRule EndRule { get; set; }

    /// <summary>Minutes before the start until which users may cancel their own bookings. Null = users cannot cancel.</summary>
    public int? CancellationDeadlineMinutes { get; set; } = Resource.DefaultCancellationDeadlineMinutes;

    /// <summary>Minutes after the current time until which a booking may start. Null = no limit.</summary>
    public int? BookingHorizonMinutes { get; set; }

    /// <summary>Minutes kept free before each booking (setup). 0 = none.</summary>
    public int BufferBeforeMinutes { get; set; }

    /// <summary>Minutes kept free after each booking (cooling, cleaning). 0 = none.</summary>
    public int BufferAfterMinutes { get; set; }

    /// <summary>True: every signed-in user has booking access. False: only holders of the access roles.</summary>
    public bool BookableByAll { get; set; }

    /// <summary>Every booking (not of an event) is a loan.</summary>
    public bool Lendable { get; set; }

    public LateFeeKind LateFeeKind { get; set; }

    /// <summary>Amount per <see cref="LateFeeUnit"/> or factor, by <see cref="LateFeeKind"/>.</summary>
    public decimal LateFee { get; set; }

    /// <summary>Unit of an amount late fee.</summary>
    public PriceUnit LateFeeUnit { get; set; } = PriceUnit.Day;

    public BookingSettings Copy() => (BookingSettings)MemberwiseClone();
}

/// <summary>Kind of a resource: booked on its own, a set booked for one of its members, or a member of a set.</summary>
public enum ResourceKind
{
    Single = 0,
    Set = 1,
    Member = 2,
}

/// <summary>
/// A bookable resource (machine, room, introduction). Its booking settings come from its <see cref="Group"/> unless
/// <see cref="Overrides"/> marks them as its own (<see cref="Own"/>, <see cref="OwnDefaultScheduleId"/>, <see cref="OwnAccessRoles"/>,
/// <see cref="OwnRoleSchedules"/>). The unmapped properties (<see cref="Price"/>, <see cref="SlotMinutes"/>, …) return the values
/// that apply; the group is loaded with every query. Setting one stores it as own value and marks it as overridden.
/// </summary>
public class Resource : ITranslatable
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 2000;
    public const int MinSlotMinutes = 5;
    public const int MaxSlotMinutes = 1440;
    public const int DefaultCancellationDeadlineMinutes = 1440;
    public const int MaxCancellationDeadlineMinutes = 525_600;
    public const int MaxBookingHorizonMinutes = 525_600;
    public const int MaxBufferMinutes = 1440;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Trimmed, upper-case name for the unique index.</summary>
    public string NormalizedName { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Translations into languages other than the content language (see <see cref="ITranslatable"/>).</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    /// <summary>
    /// Number of parallel bookings: the number of members of a set, 1 otherwise. Kept by <see cref="ResourceService"/>; not entered.
    /// </summary>
    public int Instances { get; set; } = 1;

    public ResourceKind Kind { get; set; }

    /// <summary>The set of a member; null for single resources and sets.</summary>
    public int? SetId { get; set; }

    public Resource? Set { get; set; }

    /// <summary>Members of a set. Loaded only where needed.</summary>
    public List<Resource> Members { get; set; } = [];

    /// <summary>Members cannot be booked (their set is booked instead), nor can a set without members. See <see cref="ResourceQueries.Bookable"/>.</summary>
    [NotMapped]
    public bool IsBookable => CanBeBooked(Kind, Instances);

    /// <summary>The rule of <see cref="IsBookable"/>, also for summaries; <see cref="ResourceQueries.Bookable"/> is its query form.</summary>
    public static bool CanBeBooked(ResourceKind kind, int instances) => kind != ResourceKind.Member && instances > 0;

    /// <summary>The group. Required when saving; null only in rows not yet upgraded (<see cref="ResourceOverrides.Unmigrated"/>).</summary>
    public int? GroupId { get; set; }

    public ResourceGroup? Group { get; set; }

    /// <summary>Settings taken from this resource instead of the group.</summary>
    public ResourceOverrides Overrides { get; set; }

    /// <summary>Own values; only those marked in <see cref="Overrides"/> apply.</summary>
    public BookingSettings Own { get; set; } = new();

    /// <summary>Own default schedule; set only with <see cref="ResourceOverrides.OpeningHours"/>.</summary>
    public int? OwnDefaultScheduleId { get; set; }

    /// <summary>Own access roles; used only with <see cref="ResourceOverrides.Access"/>.</summary>
    public List<ResourceRole> OwnAccessRoles { get; set; } = [];

    /// <summary>Own role schedules; used only with <see cref="ResourceOverrides.OpeningHours"/>.</summary>
    public List<ResourceRoleSchedule> OwnRoleSchedules { get; set; } = [];

    public List<ResourceOptionAssignment> Options { get; set; } = [];

    /// <summary>Options to create and assign (not required) when the resource is saved. Input only, not stored.</summary>
    [NotMapped]
    public List<NewResourceOption> NewOptions { get; set; } = [];

    /// <summary>Fields asked when booking this resource or as feedback, by <see cref="BookingFieldAssignment.Position"/>.</summary>
    public List<BookingFieldAssignment> FieldAssignments { get; set; } = [];

    /// <summary>
    /// True if the setting is taken from this resource: overridden (rows not yet upgraded override everything), or the resource has
    /// no group yet (unsaved input).
    /// </summary>
    /// <exception cref="InvalidOperationException">The setting comes from the group, but the group was not loaded, e.g. in a projection.</exception>
    public bool IsOwn(ResourceOverrides setting) =>
        (Overrides & setting) == setting
        || Group is null && (GroupId is null
            ? true
            : throw new InvalidOperationException($"Resource {Id} takes {setting} from group {GroupId}, which is not loaded."));

    private BookingSettings Source(ResourceOverrides setting) => IsOwn(setting) ? Own : Group!.Defaults;

    private void SetOwn(ResourceOverrides setting, Action<BookingSettings> set)
    {
        set(Own);
        Overrides |= setting;
    }

    /// <summary>Price per <see cref="PriceUnit"/>.</summary>
    [NotMapped]
    public decimal Price { get => Source(ResourceOverrides.Price).Price; set => SetOwn(ResourceOverrides.Price, s => s.Price = value); }

    [NotMapped]
    public PriceUnit PriceUnit { get => Source(ResourceOverrides.Price).PriceUnit; set => SetOwn(ResourceOverrides.Price, s => s.PriceUnit = value); }

    [NotMapped]
    public int SlotMinutes { get => Source(ResourceOverrides.SlotLength).SlotMinutes; set => SetOwn(ResourceOverrides.SlotLength, s => s.SlotMinutes = value); }

    /// <summary>Minimum booking duration in minutes. Null = one slot.</summary>
    [NotMapped]
    public int? MinDurationMinutes
    {
        get => Source(ResourceOverrides.MinDuration).MinDurationMinutes;
        set => SetOwn(ResourceOverrides.MinDuration, s => s.MinDurationMinutes = value);
    }

    /// <summary>Minutes kept free before each booking (setup). 0 = none.</summary>
    [NotMapped]
    public int BufferBeforeMinutes
    {
        get => Source(ResourceOverrides.Buffers).BufferBeforeMinutes;
        set => SetOwn(ResourceOverrides.Buffers, s => s.BufferBeforeMinutes = value);
    }

    /// <summary>Minutes kept free after each booking (cooling, cleaning). 0 = none.</summary>
    [NotMapped]
    public int BufferAfterMinutes
    {
        get => Source(ResourceOverrides.Buffers).BufferAfterMinutes;
        set => SetOwn(ResourceOverrides.Buffers, s => s.BufferAfterMinutes = value);
    }

    [NotMapped]
    public EndRule EndRule { get => Source(ResourceOverrides.EndRule).EndRule; set => SetOwn(ResourceOverrides.EndRule, s => s.EndRule = value); }

    /// <summary>Minutes before the start until which users may cancel their own bookings. Null = users cannot cancel.</summary>
    [NotMapped]
    public int? CancellationDeadlineMinutes
    {
        get => Source(ResourceOverrides.CancellationDeadline).CancellationDeadlineMinutes;
        set => SetOwn(ResourceOverrides.CancellationDeadline, s => s.CancellationDeadlineMinutes = value);
    }

    /// <summary>Minutes after the current time until which a booking may start. Null = no limit.</summary>
    [NotMapped]
    public int? BookingHorizonMinutes
    {
        get => Source(ResourceOverrides.BookingHorizon).BookingHorizonMinutes;
        set => SetOwn(ResourceOverrides.BookingHorizon, s => s.BookingHorizonMinutes = value);
    }

    /// <summary>Every booking (not of an event) is a loan.</summary>
    [NotMapped]
    public bool Lendable { get => Source(ResourceOverrides.Lending).Lendable; set => SetOwn(ResourceOverrides.Lending, s => s.Lendable = value); }

    [NotMapped]
    public LateFeeKind LateFeeKind { get => Source(ResourceOverrides.Lending).LateFeeKind; set => SetOwn(ResourceOverrides.Lending, s => s.LateFeeKind = value); }

    /// <summary>Amount per <see cref="LateFeeUnit"/> or factor, by <see cref="LateFeeKind"/>.</summary>
    [NotMapped]
    public decimal LateFee { get => Source(ResourceOverrides.Lending).LateFee; set => SetOwn(ResourceOverrides.Lending, s => s.LateFee = value); }

    [NotMapped]
    public PriceUnit LateFeeUnit { get => Source(ResourceOverrides.Lending).LateFeeUnit; set => SetOwn(ResourceOverrides.Lending, s => s.LateFeeUnit = value); }

    /// <summary>Latest start the booking horizon allows at <paramref name="now"/>; null = no limit.</summary>
    public DateTime? LatestStart(DateTime now) => BookingHorizonMinutes is { } horizon ? now.AddMinutes(horizon) : null;

    /// <summary>True: every signed-in user has booking access. False: only holders of <see cref="AccessRoleIds"/>.</summary>
    [NotMapped]
    public bool BookableByAll { get => Source(ResourceOverrides.Access).BookableByAll; set => SetOwn(ResourceOverrides.Access, s => s.BookableByAll = value); }

    /// <summary>Default schedule that applies; 0 if none is set.</summary>
    [NotMapped]
    public int DefaultScheduleId
    {
        get => (IsOwn(ResourceOverrides.OpeningHours) ? OwnDefaultScheduleId : Group!.DefaultScheduleId) ?? 0;
        set
        {
            OwnDefaultScheduleId = value;
            Overrides |= ResourceOverrides.OpeningHours;
        }
    }

    /// <summary>Access roles that apply (meaningful when not <see cref="BookableByAll"/>).</summary>
    [NotMapped]
    public IEnumerable<string> AccessRoleIds =>
        IsOwn(ResourceOverrides.Access) ? OwnAccessRoles.Select(r => r.RoleId) : Group!.AccessRoles.Select(r => r.RoleId);

    /// <summary>Role schedules that apply.</summary>
    [NotMapped]
    public IReadOnlyList<ResourceRoleSchedule> RoleSchedules =>
        IsOwn(ResourceOverrides.OpeningHours)
            ? OwnRoleSchedules
            : Group!.RoleSchedules.Select(r => new ResourceRoleSchedule { ResourceId = Id, RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList();

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public int EffectiveMinDurationMinutes => MinDurationMinutes ?? SlotMinutes;

    /// <summary>The settings that apply, as one value.</summary>
    public BookingSettings Applied() => new()
    {
        Price = Price,
        PriceUnit = PriceUnit,
        SlotMinutes = SlotMinutes,
        MinDurationMinutes = MinDurationMinutes,
        EndRule = EndRule,
        CancellationDeadlineMinutes = CancellationDeadlineMinutes,
        BookingHorizonMinutes = BookingHorizonMinutes,
        BufferBeforeMinutes = BufferBeforeMinutes,
        BufferAfterMinutes = BufferAfterMinutes,
        BookableByAll = BookableByAll,
        Lendable = Lendable,
        LateFeeKind = LateFeeKind,
        LateFee = LateFee,
        LateFeeUnit = LateFeeUnit,
    };

    /// <summary>
    /// Clears own values of settings that are not overridden, so the stored row holds only what applies. Without a loaded group nothing
    /// is cleared.
    /// </summary>
    public void ClearInherited()
    {
        if (Group is null)
        {
            return;
        }

        var defaults = new BookingSettings();
        if (!Has(ResourceOverrides.Price))
        {
            Own.Price = defaults.Price;
            Own.PriceUnit = defaults.PriceUnit;
        }

        if (!Has(ResourceOverrides.SlotLength))
        {
            Own.SlotMinutes = defaults.SlotMinutes;
        }

        if (!Has(ResourceOverrides.MinDuration))
        {
            Own.MinDurationMinutes = defaults.MinDurationMinutes;
        }

        if (!Has(ResourceOverrides.EndRule))
        {
            Own.EndRule = defaults.EndRule;
        }

        if (!Has(ResourceOverrides.CancellationDeadline))
        {
            Own.CancellationDeadlineMinutes = defaults.CancellationDeadlineMinutes;
        }

        if (!Has(ResourceOverrides.BookingHorizon))
        {
            Own.BookingHorizonMinutes = defaults.BookingHorizonMinutes;
        }

        if (!Has(ResourceOverrides.Buffers))
        {
            Own.BufferBeforeMinutes = defaults.BufferBeforeMinutes;
            Own.BufferAfterMinutes = defaults.BufferAfterMinutes;
        }

        if (!Has(ResourceOverrides.Access))
        {
            Own.BookableByAll = defaults.BookableByAll;
            OwnAccessRoles.Clear();
        }
        else if (Own.BookableByAll)
        {
            OwnAccessRoles.Clear();
        }

        if (!Has(ResourceOverrides.Lending))
        {
            Own.Lendable = defaults.Lendable;
            Own.LateFeeKind = defaults.LateFeeKind;
            Own.LateFee = defaults.LateFee;
            Own.LateFeeUnit = defaults.LateFeeUnit;
        }

        if (!Has(ResourceOverrides.OpeningHours))
        {
            OwnDefaultScheduleId = null;
            OwnRoleSchedules.Clear();
        }
    }

    private bool Has(ResourceOverrides setting) => (Overrides & setting) == setting;

    /// <summary>Unsaved resource with all settings, overrides, options, roles and role schedules of this one, named <paramref name="name"/>.</summary>
    public Resource CopyAsNew(string name, Func<string, string>? renameTranslation = null) => new()
    {
        Name = name,
        Description = Description,
        Translations = Localized.CopyRenamed(Translations, renameTranslation ?? (n => n)),
        // A copy of a set starts without members.
        Instances = Kind == ResourceKind.Set ? 0 : 1,
        Kind = Kind,
        SetId = SetId,
        GroupId = GroupId,
        Group = Group,
        Overrides = Overrides,
        Own = Own.Copy(),
        OwnDefaultScheduleId = OwnDefaultScheduleId,
        OwnAccessRoles = OwnAccessRoles.Select(r => new ResourceRole { RoleId = r.RoleId }).ToList(),
        OwnRoleSchedules = OwnRoleSchedules.Select(r => new ResourceRoleSchedule { RoleId = r.RoleId, ScheduleId = r.ScheduleId }).ToList(),
        Options = Options.Select(o => new ResourceOptionAssignment { OptionId = o.OptionId, Required = o.Required }).ToList(),
        FieldAssignments = FieldAssignments.OrderBy(a => a.Position)
            .Select(a => new BookingFieldAssignment { FieldId = a.FieldId, Position = a.Position, Required = a.Required }).ToList(),
    };
}

/// <summary>Role whose holders have booking access to a resource that overrides the access.</summary>
public class ResourceRole
{
    public int ResourceId { get; set; }

    public string RoleId { get; set; } = "";
}

/// <summary>Schedule that applies to holders of a role in addition to the default schedule.</summary>
public class ResourceRoleSchedule
{
    public int ResourceId { get; set; }

    public string RoleId { get; set; } = "";

    public int ScheduleId { get; set; }
}

/// <summary>Group of resources: orders and filters them and holds their booking defaults.</summary>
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

    /// <summary>Booking defaults of the resources.</summary>
    public BookingSettings Defaults { get; set; } = new() { BookableByAll = true };

    /// <summary>Default schedule of the resources. Required when saving; null only in rows not yet upgraded.</summary>
    public int? DefaultScheduleId { get; set; }

    public OpeningHoursSchedule? DefaultSchedule { get; set; }

    /// <summary>Roles with booking access when <see cref="BookingSettings.BookableByAll"/> is false.</summary>
    public List<ResourceGroupRole> AccessRoles { get; set; } = [];

    public List<ResourceGroupRoleSchedule> RoleSchedules { get; set; } = [];

    /// <summary>Fields of every resource of the group, asked before the resource's own fields.</summary>
    public List<BookingFieldAssignment> FieldAssignments { get; set; } = [];
}

public class ResourceGroupRole
{
    public int GroupId { get; set; }

    public string RoleId { get; set; } = "";
}

/// <summary>Schedule that applies to holders of a role in addition to the group's default schedule.</summary>
public class ResourceGroupRoleSchedule
{
    public int GroupId { get; set; }

    public string RoleId { get; set; } = "";

    public int ScheduleId { get; set; }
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
