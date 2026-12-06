using Slotter.Bookables;

namespace Slotter.Events;

public enum EventStatus
{
    Scheduled,
    Cancelled,
}

/// <summary>How an event occupies a resource: used instances become bookings, blocked instances a blocked time.</summary>
public enum EventResourceMode
{
    Use,
    Block,
}

/// <summary>
/// An event such as an introduction or a workshop. <see cref="Start"/> and <see cref="End"/> are local wall-clock times of the
/// installation time zone (end exclusive); other timestamps are UTC.
/// </summary>
public class Event
{
    /// <summary>Equals the blocked time reason limit: the name is the reason of the event's blocked times.</summary>
    public const int NameMaxLength = BlockedTimes.BlockedTime.ReasonMaxLength;
    public const int DescriptionMaxLength = 4000;
    public const int CancellationReasonMaxLength = 500;
    public const int MaxPlaces = 999;
    public const int MaxInstances = 99;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    /// <summary>Null = no number of places set.</summary>
    public int? Places { get; set; }

    /// <summary>Fee per participant in <c>App:Currency</c>; null = free. Charged by registration, not by this feature.</summary>
    public decimal? Fee { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? ResponsibleUserId { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>UTC of the last save; the version a change is checked against.</summary>
    public DateTime ChangedAt { get; set; }

    public EventStatus Status { get; set; }

    public DateTime? CancelledAt { get; set; }

    public string? CancelledById { get; set; }

    public string? CancellationReason { get; set; }

    public List<EventResource> Resources { get; set; } = [];
}

public class EventResource
{
    public int EventId { get; set; }

    public int ResourceId { get; set; }

    public Resource? Resource { get; set; }

    public EventResourceMode Mode { get; set; }

    /// <summary>Used or blocked instances; null = all.</summary>
    public int? Instances { get; set; }
}

public enum EventChangeKind
{
    Created,
    Changed,
    Cancelled,
}

/// <summary>
/// One entry of an event's history. <see cref="Fields"/> holds the old and new lines of each changed field for
/// <see cref="EventChangeKind.Changed"/> and the reason for <see cref="EventChangeKind.Cancelled"/>; see <see cref="EventHistory"/>.
/// </summary>
public class EventChange
{
    public int Id { get; set; }

    public int EventId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>The acting user. Null after that account was deleted.</summary>
    public string? ActorId { get; set; }

    public EventChangeKind Kind { get; set; }

    public List<EventFieldChange> Fields { get; set; } = [];
}

/// <param name="Field">One of <see cref="EventHistory.Fields"/>.</param>
public sealed record EventFieldChange(string Field, IReadOnlyList<string> Before, IReadOnlyList<string> After);
