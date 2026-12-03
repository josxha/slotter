namespace Slotter.OpeningHours;

/// <summary>Parent relations between schedules.</summary>
public static class ScheduleGraph
{
    /// <summary>Ids of all schedules limited by <paramref name="id"/> directly or indirectly (excluding <paramref name="id"/>).</summary>
    public static HashSet<int> Descendants(IEnumerable<OpeningHoursSchedule> all, int id)
    {
        var children = all.Where(s => s.ParentScheduleId is not null)
            .ToLookup(s => s.ParentScheduleId!.Value, s => s.Id);
        var result = new HashSet<int>();
        var pending = new Stack<int>([id]);
        while (pending.TryPop(out var current))
        {
            foreach (var child in children[current])
            {
                if (child != id && result.Add(child))
                {
                    pending.Push(child);
                }
            }
        }

        return result;
    }

    /// <summary>Schedules that may become the parent of <paramref name="id"/>: all except itself and its descendants.</summary>
    public static List<OpeningHoursSchedule> ParentCandidates(IReadOnlyCollection<OpeningHoursSchedule> all, int id)
    {
        if (id == 0)
        {
            return all.ToList();
        }

        var excluded = Descendants(all, id);
        excluded.Add(id);
        return all.Where(s => !excluded.Contains(s.Id)).ToList();
    }
}
