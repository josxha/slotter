namespace Slotter.Events;

/// <summary>
/// Instances of one resource occupied by something an event cannot override: a blocked time (<see cref="BlockedTimeId"/>) or a
/// booking of another event (<see cref="EventId"/>). <see cref="End"/> is <see cref="DateTime.MaxValue"/> for an open end.
/// </summary>
public readonly record struct Occupation(DateTime Start, DateTime End, int Count, int? BlockedTimeId = null, int? EventId = null);

/// <summary>Availability of a resource for an event. Pure: the caller supplies the occupations of one resource.</summary>
public static class EventAvailability
{
    /// <summary>
    /// The occupations that, together with <paramref name="needed"/> instances, exceed <paramref name="instances"/> at some moment of
    /// [<paramref name="start"/>, <paramref name="end"/>); empty if the resource is available. The count only rises at a start, so it is
    /// checked at <paramref name="start"/> and at every start inside the period.
    /// </summary>
    public static IReadOnlyList<Occupation> Blocking(int instances, int needed, DateTime start, DateTime end, IReadOnlyList<Occupation> others)
    {
        var active = others.Where(o => o.Count > 0 && o.Start < end && start < o.End).ToList();
        var result = new List<Occupation>();
        var points = active.Select(o => o.Start).Where(p => p > start && p < end).Append(start).Distinct();
        foreach (var point in points)
        {
            var at = active.Where(o => o.Start <= point && point < o.End).ToList();
            if (at.Sum(o => o.Count) + needed > instances)
            {
                result.AddRange(at.Where(o => !result.Contains(o)));
            }
        }

        return result.OrderBy(o => o.Start).ToList();
    }
}
