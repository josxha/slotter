using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;
using Slotter.Data;

namespace Slotter.BlockedTimes;

/// <summary>Queries shared by the booking and blocked time services.</summary>
public static class BlockedTimeQueries
{
    /// <summary>
    /// Blocked times of <paramref name="resourceId"/> or of its members that overlap [<paramref name="from"/>, <paramref name="to"/>),
    /// untracked. <see cref="BlockedTime.Resources"/> holds only the rows of the resource and its members, as
    /// <see cref="Intervals(IEnumerable{BlockedTime}, int, int)"/> expects.
    /// </summary>
    public static Task<List<BlockedTime>> OverlappingAsync(ApplicationDbContext db, int resourceId, DateTime from, DateTime to,
        int? excludeId, CancellationToken ct) =>
        db.BlockedTimes.AsNoTracking()
            .Include(b => b.Resources.Where(r => r.ResourceId == resourceId || r.Resource!.SetId == resourceId))
            .Where(b => b.Id != excludeId && b.Resources.Any(r => r.ResourceId == resourceId || r.Resource!.SetId == resourceId)
                        && b.Start < to && (b.End == null || from < b.End))
            .OrderBy(b => b.Start).ThenBy(b => b.Id)
            .ToListAsync(ct);

    /// <summary>
    /// Reasons of <paramref name="blocked"/> as shown in the current UI language, by block id: the event name in that language for
    /// blocks of events, otherwise the stored reason.
    /// </summary>
    public static async Task<Dictionary<int, string>> ReasonsAsync(ApplicationDbContext db, IEnumerable<BlockedTime> blocked, CancellationToken ct)
    {
        var list = blocked.ToList();
        var names = await EventNamesAsync(db, list.Select(b => b.EventId), ct);
        return list.ToDictionary(b => b.Id, b => b.EventId is { } id && names.TryGetValue(id, out var name) ? name : b.Reason);
    }

    /// <summary>Names of the given events in the current UI language.</summary>
    public static async Task<Dictionary<int, string>> EventNamesAsync(ApplicationDbContext db, IEnumerable<int?> eventIds, CancellationToken ct)
    {
        var ids = eventIds.OfType<int>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var events = await db.Events.AsNoTracking().Where(e => ids.Contains(e.Id))
            .Select(e => new { e.Id, e.Name, e.Translations }).ToListAsync(ct);
        return events.ToDictionary(e => e.Id, e => Localization.Localized.LocalName(e.Name, e.Translations));
    }

    /// <summary>
    /// The blocked instances of <paramref name="blocked"/> for resource <paramref name="resourceId"/> with <paramref name="instances"/>
    /// instances, where every other row of <see cref="BlockedTime.Resources"/> is a member of it (see <see cref="OverlappingAsync"/>).
    /// </summary>
    public static List<BookedInterval> Intervals(IEnumerable<BlockedTime> blocked, int resourceId, int instances) =>
        Intervals(blocked, resourceId, instances, id => id != resourceId);

    /// <summary>
    /// The blocked instances of <paramref name="blocked"/> for resource <paramref name="resourceId"/> with <paramref name="instances"/>
    /// instances: a block of the resource blocks its number of instances; a block of a member (<paramref name="isMember"/>) blocks one.
    /// A member in several blocks counts once: each later block only adds the time not yet covered. A block with 0 instances (a check
    /// without the block) blocks no member.
    /// </summary>
    public static List<BookedInterval> Intervals(IEnumerable<BlockedTime> blocked, int resourceId, int instances, Func<int, bool> isMember)
    {
        var result = new List<BookedInterval>();
        var members = new List<(int MemberId, int Id, DateTime Start, DateTime End)>();
        foreach (var b in blocked)
        {
            if (b.Resources.Any(r => r.ResourceId == resourceId))
            {
                result.AddRange(BlockedTimeConflicts.Intervals(b.Id, b.Start, b.End, b.Instances, instances));
            }

            if (b.Instances != 0)
            {
                members.AddRange(b.Resources.Select(r => r.ResourceId).Where(id => id != resourceId && isMember(id)).Distinct()
                    .Select(m => (m, b.Id, b.Start, b.End ?? DateTime.MaxValue)));
            }
        }

        foreach (var member in members.GroupBy(x => x.MemberId))
        {
            var covered = DateTime.MinValue;
            foreach (var (_, id, start, end) in member.OrderBy(x => x.Start).ThenBy(x => x.Id))
            {
                var from = start > covered ? start : covered;
                if (from < end)
                {
                    result.Add(new BookedInterval(from, end) { BlockedTimeId = id, MemberId = member.Key });
                    covered = end;
                }
            }
        }

        return result;
    }
}
