using System.ComponentModel.DataAnnotations;

namespace Slotter.EventLog;

public sealed class EventLogOptions
{
    public const string SectionName = "EventLog";

    /// <summary>Events older than this many days are deleted once a day.</summary>
    [Range(1, 3650, ErrorMessage = "EventLog:RetentionDays must be between 1 and 3650.")]
    public int RetentionDays { get; set; } = 90;
}
