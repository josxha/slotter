using Slotter.Time;
using Slotter.Bookables;
using Slotter.Bookings;

namespace Slotter.Events;

/// <summary>
/// The data of an event without a period, used to fill the form of new events. Limits as for <see cref="Event"/>. Events created from
/// a template keep no link to it.
/// </summary>
public class EventTemplate : Localization.ITranslatable
{
    public const int MaxDurationMinutes = 365 * 24 * 60;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Translations into languages other than the content language (see <see cref="Localization.ITranslatable"/>).</summary>
    public Dictionary<string, Localization.ContentTranslation> Translations { get; set; } = [];

    /// <summary>End of a new event minus its start.</summary>
    public int DurationMinutes { get; set; }

    public int? Places { get; set; }

    public decimal? Fee { get; set; }

    /// <summary>UTC of the last save.</summary>
    public DateTime ChangedAt { get; set; }

    public List<EventTemplateResource> Resources { get; set; } = [];

    public bool RegistrationEnabled { get; set; }

    public EventRegistrationAccess RegistrationAccess { get; set; }

    public List<EventTemplateRegistrationRole> RegistrationRoles { get; set; } = [];

    public List<EventTemplateCompletionRole> CompletionRoles { get; set; } = [];

    public List<EventTemplateQuestion> Questions { get; set; } = [];

    /// <summary>Minimum number of participants of new events; see <see cref="Event.MinimumParticipants"/>.</summary>
    public int? MinimumParticipants { get; set; }

    public int? MinimumLeadAmount { get; set; }

    public TimeUnit? MinimumLeadUnit { get; set; }

    /// <summary>Required quiz of new events; see <see cref="Event.RequiredQuizId"/>.</summary>
    public int? RequiredQuizId { get; set; }

    public EventLead? MinimumLead => MinimumLeadAmount is { } amount && MinimumLeadUnit is { } unit ? new EventLead(amount, unit) : null;
}

public class EventTemplateResource
{
    public int TemplateId { get; set; }

    public int ResourceId { get; set; }

    public Resource? Resource { get; set; }

    public EventResourceMode Mode { get; set; }

    /// <summary>Used or blocked instances; null = all.</summary>
    public int? Instances { get; set; }
}

public class EventTemplateRegistrationRole
{
    public int TemplateId { get; set; }

    public string RoleId { get; set; } = "";
}

public class EventTemplateCompletionRole
{
    public int TemplateId { get; set; }

    public string RoleId { get; set; } = "";
}

/// <summary>A registration question of a template; fields as <see cref="EventQuestion"/>.</summary>
public class EventTemplateQuestion
{
    public int Id { get; set; }

    public int TemplateId { get; set; }

    /// <summary>1-based order.</summary>
    public int Position { get; set; }

    public string Label { get; set; } = "";

    public BookingAttributeType Type { get; set; }

    public bool Required { get; set; }

    public int MaxLength { get; set; } = BookingAttributeDefinition.DefaultMaxLength;

    public List<string> Choices { get; set; } = [];

    public string? Url { get; set; }
}
