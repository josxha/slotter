using Slotter.Common;

namespace Slotter.OpeningHours;

// Message arguments in this feature: strings, numbers, DateOnly, DateSpan, Where or lists of TimeRange.

/// <summary>Inclusive date range.</summary>
public readonly record struct DateSpan(DateOnly Start, DateOnly End)
{
    public int Days => End.DayNumber - Start.DayNumber + 1;
}

/// <summary>Location of a validation problem: a weekday of the base hours or of a seasonal period, or an override.</summary>
public sealed record Where(DayOfWeek? Day = null, string? Period = null, DateSpan? Override = null);

public sealed class ValidationResult
{
    public List<Message> Errors { get; } = [];
    public List<Message> Warnings { get; } = [];
    public bool IsValid => Errors.Count == 0;
}
