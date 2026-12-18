namespace Slotter.Events;

/// <summary>Start and end of the event form when one of them changes: the duration is kept where the spec asks for it.</summary>
public static class EventDuration
{
    /// <summary>A new start moves the end by the same amount. An invalid previous period (end not after start) keeps the end.</summary>
    public static (DateTime Start, DateTime End) MoveStart(DateTime start, DateTime end, DateTime newStart) =>
        end > start ? (newStart, newStart + (end - start)) : (newStart, end);

    /// <summary>A new end before the start moves the start so the duration is kept; any other end keeps the start.</summary>
    public static (DateTime Start, DateTime End) MoveEnd(DateTime start, DateTime end, DateTime newEnd) =>
        newEnd < start && end > start ? (newEnd - (end - start), newEnd) : (start, newEnd);
}
