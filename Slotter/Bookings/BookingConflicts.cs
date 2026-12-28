namespace Slotter.Bookings;

/// <summary>A booked interval (local times, end exclusive), or one blocked instance of a blocked time.</summary>
public readonly record struct BookedInterval(DateTime Start, DateTime End)
{
    /// <summary>Set if the interval is a blocked instance; <see cref="End"/> is <see cref="DateTime.MaxValue"/> for an open end.</summary>
    public int? BlockedTimeId { get; init; }

    /// <summary>Set if the interval is the block of one member of a set.</summary>
    public int? MemberId { get; init; }

    /// <summary>Set if the interval is a booking of an event.</summary>
    public int? EventId { get; init; }

    public bool Overlaps(DateTime start, DateTime end) => Start < end && start < End;
}

/// <summary>Instance limit of a resource. Pure: the caller supplies the existing bookings.</summary>
public static class BookingConflicts
{
    /// <summary>
    /// The existing bookings that leave no instance free for [<paramref name="start"/>, <paramref name="end"/>) at some moment;
    /// empty if the new booking fits. The count of overlapping bookings only rises at a start, so it is checked at the new
    /// start and at every existing start inside the interval.
    /// </summary>
    public static IReadOnlyList<BookedInterval> Check(int instances, DateTime start, DateTime end, IEnumerable<BookedInterval> existing)
    {
        var overlapping = existing.Where(b => b.Overlaps(start, end)).ToList();
        if (overlapping.Count < instances)
        {
            return [];
        }

        var points = overlapping.Select(b => b.Start).Where(s => s > start).Append(start).Distinct();
        var conflicting = new HashSet<BookedInterval>();
        foreach (var point in points)
        {
            var active = overlapping.Where(b => b.Start <= point && point < b.End).ToList();
            if (active.Count >= instances)
            {
                conflicting.UnionWith(active);
            }
        }

        return conflicting.OrderBy(b => b.Start).ThenBy(b => b.End).ToList();
    }

    /// <summary>
    /// The interval a booking counts on for the instance limit once buffers apply: from start minus the part of
    /// <paramref name="beforeMinutes"/> that exceeds <paramref name="afterMinutes"/>, until end plus <paramref name="afterMinutes"/>.
    /// Consecutive bookings on one instance are then at least the larger buffer apart, without adding both.
    /// </summary>
    public static BookedInterval Counting(DateTime start, DateTime end, int beforeMinutes, int afterMinutes) =>
        new(start.AddMinutes(-Math.Max(0, beforeMinutes - afterMinutes)), end.AddMinutes(afterMinutes));

    /// <summary>
    /// The existing bookings that leave no instance free for the new booking once the buffers of the resource count
    /// (see <see cref="Counting"/>); empty if it fits. Blocked instances count with their plain interval, clipped to the new booking:
    /// they take capacity, but a buffer may lie in a blocked time. Only bookings are returned.
    /// </summary>
    public static IReadOnlyList<BookedInterval> CheckBuffers(int instances, int beforeMinutes, int afterMinutes, DateTime start, DateTime end,
        IEnumerable<BookedInterval> existing)
    {
        if (beforeMinutes == 0 && afterMinutes == 0)
        {
            return [];
        }

        var counted = Counting(start, end, beforeMinutes, afterMinutes);
        var bookings = existing
            .Where(b => b.BlockedTimeId is null)
            .Select(b => (Booking: b, Counted: Counting(b.Start, b.End, beforeMinutes, afterMinutes) with { EventId = b.EventId }))
            .ToList();
        var blocked = existing
            .Where(b => b.BlockedTimeId is not null && b.Overlaps(start, end))
            .Select(b => b with { Start = b.Start < start ? start : b.Start, End = b.End > end ? end : b.End });
        var conflicting = Check(instances, counted.Start, counted.End, bookings.Select(b => b.Counted).Concat(blocked)).ToHashSet();
        return bookings.Where(b => conflicting.Contains(b.Counted)).Select(b => b.Booking).Distinct().OrderBy(b => b.Start).ThenBy(b => b.End).ToList();
    }
}
