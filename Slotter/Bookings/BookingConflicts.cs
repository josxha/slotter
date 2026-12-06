namespace Slotter.Bookings;

/// <summary>A booked interval (local times, end exclusive), or one blocked instance of a blocked time.</summary>
public readonly record struct BookedInterval(DateTime Start, DateTime End)
{
    /// <summary>Set if the interval is a blocked instance; <see cref="End"/> is <see cref="DateTime.MaxValue"/> for an open end.</summary>
    public int? BlockedTimeId { get; init; }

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
}
