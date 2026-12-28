using Slotter.Bookables;

namespace Slotter.BlockedTimes;

/// <summary>
/// A period in which resources are not bookable; the UI and the specs call it a block. <see cref="Start"/> and <see cref="End"/>
/// are local wall-clock times of the installation time zone (end exclusive); other timestamps are UTC.
/// </summary>
public class BlockedTime
{
    public const int ReasonMaxLength = 200;
    public const int MaxInstances = 99;

    public int Id { get; set; }

    public DateTime Start { get; set; }

    /// <summary>Null = until further notice.</summary>
    public DateTime? End { get; set; }

    public string Reason { get; set; } = "";

    /// <summary>Null after that account was deleted.</summary>
    public string? CreatedById { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC of the last save; the version a change is checked against.</summary>
    public DateTime ChangedAt { get; set; }

    public List<BlockedTimeResource> Resources { get; set; } = [];

    /// <summary>Set if the blocked time belongs to an event; it is then changed only through the event.</summary>
    public int? EventId { get; set; }
}

public class BlockedTimeResource
{
    public int BlockedTimeId { get; set; }

    public int ResourceId { get; set; }

    public Resource? Resource { get; set; }

    /// <summary>Blocked instances of the resource; null = all. 0 only in checks that leave the blocked time out.</summary>
    public int? Instances { get; set; }
}
