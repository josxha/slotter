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

    /// <summary>Blocked instances per resource; null = all.</summary>
    public int? Instances { get; set; }

    public string Reason { get; set; } = "";

    /// <summary>Null after that account was deleted.</summary>
    public string? CreatedById { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC of the last save; the version a change is checked against.</summary>
    public DateTime ChangedAt { get; set; }

    public List<BlockedTimeResource> Resources { get; set; } = [];

    /// <summary>
    /// Selected instances. If a resource has rows here, exactly these instances of it are blocked and <see cref="Instances"/> is null;
    /// a resource without rows has <see cref="Instances"/> blocked.
    /// </summary>
    public List<BlockedTimeInstance> SelectedInstances { get; set; } = [];

    /// <summary>Instances of <paramref name="resourceId"/> (with <paramref name="instances"/> instances) this block blocks.</summary>
    public int BlockedCount(int resourceId, int instances)
    {
        var selected = SelectedInstances.Where(i => i.ResourceId == resourceId).ToList();
        return selected.Count == 0
            ? BlockedTimeConflicts.Blocked(Instances, instances)
            : Math.Min(selected.Select(i => i.Key).Distinct().Count(), instances);
    }

    /// <summary>Set if the blocked time belongs to an event; it is then changed only through the event.</summary>
    public int? EventId { get; set; }
}

public class BlockedTimeResource
{
    public int BlockedTimeId { get; set; }

    public int ResourceId { get; set; }

    public Resource? Resource { get; set; }
}

/// <summary>An instance selected by a blocked time. <see cref="InstanceName"/> keeps the name after the instance was removed.</summary>
public class BlockedTimeInstance
{
    public int Id { get; set; }

    public int BlockedTimeId { get; set; }

    public int ResourceId { get; set; }

    /// <summary>Null after the instance was removed from its resource.</summary>
    public int? InstanceId { get; set; }

    public string InstanceName { get; set; } = "";

    /// <summary>Identifies the instance for counting; a removed instance counts by its row.</summary>
    public string Key => InstanceId is { } id ? $"i{id}" : $"r{Id}";
}
