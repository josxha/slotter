using Slotter.Bookables;
using Slotter.OpeningHours;

namespace Slotter.Bookings;

/// <param name="Schedules">The schedules that apply to the user the booking is for, with parents loaded.</param>
/// <param name="Booked">Uncancelled bookings and blocked instances of the resource around the days in question, bookings including those
/// whose buffers reach the days.</param>
/// <param name="Overrides">Rules the booking user may override; times that only violate them are offered.</param>
public sealed record SlotResource(Resource Resource, IReadOnlyList<OpeningHoursSchedule> Schedules, IReadOnlyList<BookedInterval> Booked,
    RuleOverrides Overrides = default);

/// <summary>Rules the booking user may override: violations are warnings (see "Ignore buffer times", "Ignore minimum duration").</summary>
public readonly record struct RuleOverrides(bool Buffers, bool MinimumDuration);

/// <summary>One requested resource: a single resource, or any one of several candidates (e.g. any resource of a group).</summary>
public sealed record SlotItem(IReadOnlyList<SlotResource> Candidates);

/// <summary>
/// Free start times for a booking of several items with a fixed duration, by the rules of <see cref="BookingRules.Check"/>
/// (opening hours with end rule, minimum duration, slot grid), "start not in the past" and <see cref="BookingConflicts"/>.
/// Access and option values do not depend on the time and are not checked here.
/// </summary>
public static class BookingSlots
{
    /// <summary>Least common multiple of the slot lengths; 30 without resources.</summary>
    public static int Grid(IEnumerable<Resource> resources) =>
        resources.Select(r => r.SlotMinutes).DefaultIfEmpty(30).Aggregate(Lcm);

    /// <summary>
    /// Shortest allowed duration of items with candidates: per item the smallest effective minimum of its candidates, of these the
    /// longest, rounded up to the grid of all candidates.
    /// </summary>
    /// <remarks>With <paramref name="ignoreMinimum"/> (the booking user holds "Ignore minimum duration") the grid.</remarks>
    public static int MinDuration(IReadOnlyList<IReadOnlyCollection<Resource>> items, bool ignoreMinimum = false)
    {
        var grid = Grid(items.SelectMany(i => i));
        if (ignoreMinimum)
        {
            return grid;
        }

        var min = items.Where(i => i.Count > 0).Select(i => i.Min(r => r.EffectiveMinDurationMinutes)).DefaultIfEmpty(grid).Max();
        return (int)Math.Ceiling((double)min / grid) * grid;
    }

    /// <summary>
    /// Starts on <paramref name="day"/> (local date) on the grid of all candidates at which every item has at least one candidate that
    /// can be booked for <paramref name="durationMinutes"/>. Empty without items, with an item without candidates, or if the duration
    /// is not a positive multiple of the grid of at least the minimum.
    /// </summary>
    public static List<DateTime> FreeStarts(DateTime day, int durationMinutes, IReadOnlyList<SlotItem> items, DateTime now)
    {
        var all = items.SelectMany(i => i.Candidates).Select(c => c.Resource).ToList();
        var grid = Grid(all);
        if (items.Count == 0 || items.Any(i => i.Candidates.Count == 0) || durationMinutes <= 0 || durationMinutes % grid != 0
            || durationMinutes < MinDuration(items.Select(i => (IReadOnlyCollection<Resource>)i.Candidates.Select(c => c.Resource).ToList()).ToList(),
                items.SelectMany(i => i.Candidates).All(c => c.Overrides.MinimumDuration)))
        {
            return [];
        }

        var starts = new List<DateTime>();
        for (var minute = 0; minute < 1440; minute += grid)
        {
            var start = day.Date.AddMinutes(minute);
            var end = start.AddMinutes(durationMinutes);
            if (items.All(i => i.Candidates.Any(c => Fits(c, start, end, now))))
            {
                starts.Add(start);
            }
        }

        return starts;
    }

    /// <summary>The candidates of <paramref name="item"/> that can be booked from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public static List<Resource> FreeCandidates(SlotItem item, DateTime start, DateTime end, DateTime now) =>
        item.Candidates.Where(c => Fits(c, start, end, now)).Select(c => c.Resource).ToList();

    private static bool Fits(SlotResource slot, DateTime start, DateTime end, DateTime now) =>
        // Same rule as "start not in the past": the running slot may still be booked.
        start.AddMinutes(slot.Resource.SlotMinutes) > now
        && BookingRules.IsOnSlotBoundary(start, slot.Resource.SlotMinutes)
        // The end can miss the slot grid after midnight if the grid does not divide a day (e.g. 50 minutes).
        && BookingRules.IsOnSlotBoundary(end, slot.Resource.SlotMinutes)
        && (slot.Overrides.MinimumDuration || (end - start).TotalMinutes >= slot.Resource.EffectiveMinDurationMinutes)
        && slot.Schedules.Any(s => BookingRules.FitsOpeningHours(slot.Resource.EndRule, s, start, end))
        && BookingConflicts.Check(slot.Resource.Instances, start, end, slot.Booked).Count == 0
        && (slot.Overrides.Buffers
            || BookingConflicts.CheckBuffers(slot.Resource.Instances, slot.Resource.BufferBeforeMinutes, slot.Resource.BufferAfterMinutes, start, end,
                slot.Booked).Count == 0);

    private static int Lcm(int a, int b) => a / Gcd(a, b) * b;

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}
