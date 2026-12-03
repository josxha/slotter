namespace Slotter.OpeningHours;

/// <summary>Localizable message: resource key plus raw arguments, formatted by the UI.</summary>
/// <remarks>Arguments are strings, numbers, <see cref="DateOnly"/>, <see cref="DateSpan"/>,
/// <see cref="Where"/> or lists of <see cref="TimeRange"/>.</remarks>
public sealed record Message(string Key, params object[] Args);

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
