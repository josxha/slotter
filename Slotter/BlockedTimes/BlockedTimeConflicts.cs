using Slotter.Bookings;

namespace Slotter.BlockedTimes;

/// <summary>A booking of one resource as input for <see cref="BlockedTimeConflicts.Find"/>.</summary>
public readonly record struct BookingSpan(int BookingId, DateTime Start, DateTime End);

/// <summary>Blocked instances and conflicting bookings. Pure: the caller supplies blocked times and bookings of one resource.</summary>
public static class BlockedTimeConflicts
{
    /// <summary>Instances blocked by one blocked time: <paramref name="blocked"/> (null = all), at most <paramref name="instances"/>.</summary>
    public static int Blocked(int? blocked, int instances) => Math.Clamp(blocked ?? instances, 0, instances);

    /// <summary>
    /// One <see cref="BookedInterval"/> per blocked instance, so the instance check treats blocked instances like bookings.
    /// An open end becomes <see cref="DateTime.MaxValue"/>.
    /// </summary>
    public static IEnumerable<BookedInterval> Intervals(int blockedTimeId, DateTime start, DateTime? end, int? blocked, int instances) =>
        Enumerable.Repeat(new BookedInterval(start, end ?? DateTime.MaxValue) { BlockedTimeId = blockedTimeId }, Blocked(blocked, instances));

    /// <summary>
    /// The bookings that, together with blocked instances, exceed <paramref name="instances"/> at some moment of
    /// [<paramref name="start"/>, <paramref name="end"/>). <paramref name="blocked"/> contains the intervals of all blocked times of the
    /// resource including the new or changed one. The count only rises at a start, so it is checked at <paramref name="start"/> and at
    /// every start inside the period.
    /// </summary>
    public static IReadOnlySet<int> Find(int instances, DateTime start, DateTime? end, IReadOnlyList<BookedInterval> blocked,
        IReadOnlyList<BookingSpan> bookings)
    {
        var until = end ?? DateTime.MaxValue;
        var activeBlocked = blocked.Where(b => b.Overlaps(start, until)).ToList();
        var activeBookings = bookings.Where(b => b.Start < until && start < b.End).ToList();
        var result = new HashSet<int>();
        if (activeBookings.Count == 0)
        {
            return result;
        }

        var points = activeBlocked.Select(b => b.Start).Concat(activeBookings.Select(b => b.Start))
            .Where(p => p > start && p < until)
            .Append(start)
            .Distinct();
        foreach (var point in points)
        {
            var blockedCount = activeBlocked.Count(b => b.Start <= point && point < b.End);
            var booked = activeBookings.Where(b => b.Start <= point && point < b.End).ToList();
            if (blockedCount > 0 && blockedCount + booked.Count > instances)
            {
                result.UnionWith(booked.Select(b => b.BookingId));
            }
        }

        return result;
    }
}
