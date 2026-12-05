using Slotter.Bookables;
using Slotter.OpeningHours;

namespace Slotter.Bookings;

/// <param name="Schedules">The schedules that apply to the user the booking is for, with parents loaded.</param>
/// <param name="Booked">Uncancelled bookings of the resource around the days in question.</param>
public sealed record SlotResource(Resource Resource, IReadOnlyList<OpeningHoursSchedule> Schedules, IReadOnlyList<BookedInterval> Booked);

/// <summary>
/// Free start times for a booking of several resources with a fixed duration, by the rules of <see cref="BookingRules.Check"/>
/// (opening hours with end rule, minimum duration, slot grid), "start not in the past" and <see cref="BookingConflicts"/>.
/// Access and option values do not depend on the time and are not checked here.
/// </summary>
public static class BookingSlots
{
    /// <summary>Least common multiple of the slot lengths; 30 without resources.</summary>
    public static int Grid(IEnumerable<Resource> resources) =>
        resources.Select(r => r.SlotMinutes).DefaultIfEmpty(30).Aggregate(Lcm);

    /// <summary>Shortest allowed duration: the longest effective minimum, rounded up to the grid.</summary>
    public static int MinDuration(IReadOnlyCollection<Resource> resources)
    {
        var grid = Grid(resources);
        var min = resources.Select(r => r.EffectiveMinDurationMinutes).DefaultIfEmpty(grid).Max();
        return (int)Math.Ceiling((double)min / grid) * grid;
    }

    /// <summary>
    /// Starts on <paramref name="day"/> (local date) on the common grid at which every resource can be booked for
    /// <paramref name="durationMinutes"/>. Empty without resources or if the duration is not a positive multiple of the grid.
    /// </summary>
    public static List<DateTime> FreeStarts(DateTime day, int durationMinutes, IReadOnlyList<SlotResource> resources, DateTime now)
    {
        var grid = Grid(resources.Select(r => r.Resource));
        if (resources.Count == 0 || durationMinutes <= 0 || durationMinutes % grid != 0
            || durationMinutes < MinDuration(resources.Select(r => r.Resource).ToList()))
        {
            return [];
        }

        var shortestSlot = resources.Min(r => r.Resource.SlotMinutes);
        var starts = new List<DateTime>();
        for (var minute = 0; minute < 1440; minute += grid)
        {
            var start = day.Date.AddMinutes(minute);
            var end = start.AddMinutes(durationMinutes);
            if (start.AddMinutes(shortestSlot) > now && resources.All(r => Fits(r, start, end)))
            {
                starts.Add(start);
            }
        }

        return starts;
    }

    private static bool Fits(SlotResource slot, DateTime start, DateTime end) =>
        // The end can miss the slot grid after midnight if the grid does not divide a day (e.g. 50 minutes).
        BookingRules.IsOnSlotBoundary(end, slot.Resource.SlotMinutes)
        && slot.Schedules.Any(s => BookingRules.FitsOpeningHours(slot.Resource.EndRule, s, start, end))
        && BookingConflicts.Check(slot.Resource.Instances, start, end, slot.Booked).Count == 0;

    private static int Lcm(int a, int b) => a / Gcd(a, b) * b;

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}
