using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;
using Slotter.Data;

namespace Slotter.BlockedTimes;

/// <summary>Queries shared by the booking and blocked time services.</summary>
public static class BlockedTimeQueries
{
    /// <summary>Blocked times of <paramref name="resourceId"/> that overlap [<paramref name="from"/>, <paramref name="to"/>), untracked.</summary>
    public static Task<List<BlockedTime>> OverlappingAsync(ApplicationDbContext db, int resourceId, DateTime from, DateTime to,
        int? excludeId, CancellationToken ct) =>
        db.BlockedTimes.AsNoTracking()
            .Where(b => b.Id != excludeId && b.Resources.Any(r => r.ResourceId == resourceId)
                        && b.Start < to && (b.End == null || from < b.End))
            .OrderBy(b => b.Start).ThenBy(b => b.Id)
            .ToListAsync(ct);

    /// <summary>The blocked instances of <paramref name="blocked"/> for a resource with <paramref name="instances"/> instances.</summary>
    public static List<BookedInterval> Intervals(IEnumerable<BlockedTime> blocked, int instances) =>
        blocked.SelectMany(b => BlockedTimeConflicts.Intervals(b.Id, b.Start, b.End, b.Instances, instances)).ToList();
}
