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
    /// instances. An instance selected by several blocks counts once: each later block only adds the time not yet covered.
    /// </summary>
    public static List<BookedInterval> Intervals(IEnumerable<BlockedTime> blocked, int resourceId, int instances)
    {
        var result = new List<BookedInterval>();
        var selected = new List<(string Key, int Id, DateTime Start, DateTime End)>();
        foreach (var b in blocked)
        {
            var rows = b.SelectedInstances.Where(i => i.ResourceId == resourceId).ToList();
            if (rows.Count == 0)
            {
                result.AddRange(BlockedTimeConflicts.Intervals(b.Id, b.Start, b.End, b.Instances, instances));
            }
            else
            {
                selected.AddRange(rows.Select(i => i.Key).Distinct().Select(k => (k, b.Id, b.Start, b.End ?? DateTime.MaxValue)));
            }
        }

        foreach (var instance in selected.GroupBy(x => x.Key))
        {
            var covered = DateTime.MinValue;
            foreach (var (_, id, start, end) in instance.OrderBy(x => x.Start).ThenBy(x => x.Id))
            {
                var from = start > covered ? start : covered;
                if (from < end)
                {
                    result.Add(new BookedInterval(from, end) { BlockedTimeId = id });
                    covered = end;
                }
            }
        }

        return result;
    }
}
