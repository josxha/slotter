using Slotter.Bookables;
using Slotter.OpeningHours;

namespace Slotter.Bookings;

/// <param name="Schedules">The schedules that apply to the user the booking is for, with parents loaded.</param>
/// <param name="Booked">Uncancelled bookings and blocked instances of the resource around the days in question, bookings including those
/// whose buffers reach the days.</param>
/// <param name="Overrides">Rules the booking user may override; times that only violate them are offered.</param>
public sealed record SlotResource(Resource Resource, IReadOnlyList<OpeningHoursSchedule> Schedules, IReadOnlyList<BookedInterval> Booked,
    RuleOverrides Overrides = default);

/// <summary>
/// Rules the booking user may override: violations are warnings (see "Ignore buffer times", "Ignore minimum duration",
/// "Ignore booking horizon").
/// </summary>
public readonly record struct RuleOverrides(bool Buffers, bool MinimumDuration, bool BookingHorizon = false);

/// <summary>
/// The requested resource: a single resource, or any one of several candidates (e.g. any resource of a group).
/// <paramref name="RuleValue"/>: the selected option value with booking rules, which replaces the rules of each candidate.
/// </summary>
public sealed record SlotItem(IReadOnlyList<SlotResource> Candidates, ResourceOptionValue? RuleValue = null);

/// <summary>
/// Free start times for a booking with a fixed duration, by the rules of <see cref="BookingRules.Check"/> (opening hours with end rule,
/// minimum duration, slot grid), "start not in the past", the booking horizon and <see cref="BookingConflicts"/>. Access and option values do not depend
/// on the time and are not checked here.
/// </summary>
public static class BookingSlots
{
    /// <summary>Least common multiple of the slot lengths of the candidates; 30 without candidates.</summary>
    public static int Grid(IEnumerable<Resource> candidates) =>
        candidates.Select(r => r.SlotMinutes).DefaultIfEmpty(30).Aggregate(Lcm);

    /// <summary>
    /// Step of the duration: the grid, or with <paramref name="ruleValue"/> the least common multiple of the grid and the value's
    /// duration step (see <see cref="BookingRules.Effective"/>).
    /// </summary>
    public static int Step(IReadOnlyCollection<Resource> candidates, ResourceOptionValue? ruleValue = null) =>
        candidates.Select(r => BookingRules.Effective(r, Values(ruleValue)).Step).Aggregate(Grid(candidates), Lcm);

    /// <summary>
    /// Shortest allowed duration: the shortest effective minimum of the candidates (one fitting candidate is enough), rounded up to
    /// their step.
    /// </summary>
    /// <remarks>With <paramref name="ignoreMinimum"/> (the booking user holds "Ignore minimum duration") the step.</remarks>
    public static int MinDuration(IReadOnlyCollection<Resource> candidates, bool ignoreMinimum = false, ResourceOptionValue? ruleValue = null)
    {
        var step = Step(candidates, ruleValue);
        if (ignoreMinimum)
        {
            return step;
        }

        var min = candidates.Select(r => BookingRules.Effective(r, Values(ruleValue)).MinDuration).DefaultIfEmpty(step).Min();
        return (int)Math.Ceiling((double)min / step) * step;
    }

    /// <summary>
    /// Starts on <paramref name="day"/> (local date) on the grid of the candidates at which at least one candidate can be booked for
    /// <paramref name="durationMinutes"/>. Empty without candidates, or if the duration is not a positive multiple of the grid of at
    /// least the minimum (see <see cref="Step"/> and <see cref="MinDuration"/>).
    /// </summary>
    public static List<DateTime> FreeStarts(DateTime day, int durationMinutes, SlotItem item, DateTime now)
    {
        var candidates = item.Candidates.Select(c => c.Resource).ToList();
        var grid = Grid(candidates);
        if (candidates.Count == 0 || durationMinutes <= 0 || durationMinutes % Step(candidates, item.RuleValue) != 0
            || durationMinutes < MinDuration(candidates, item.Candidates.All(c => c.Overrides.MinimumDuration), item.RuleValue))
        {
            return [];
        }

        var starts = new List<DateTime>();
        for (var minute = 0; minute < 1440; minute += grid)
        {
            var start = day.Date.AddMinutes(minute);
            var end = start.AddMinutes(durationMinutes);
            if (item.Candidates.Any(c => Fits(c, item.RuleValue, start, end, now)))
            {
                starts.Add(start);
            }
        }

        return starts;
    }

    /// <summary>The candidates of <paramref name="item"/> that can be booked from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public static List<Resource> FreeCandidates(SlotItem item, DateTime start, DateTime end, DateTime now) =>
        item.Candidates.Where(c => Fits(c, item.RuleValue, start, end, now)).Select(c => c.Resource).ToList();

    private static bool Fits(SlotResource slot, ResourceOptionValue? ruleValue, DateTime start, DateTime end, DateTime now) =>
        BookingRules.Effective(slot.Resource, Values(ruleValue)) is var rules
        // Same rule as "start not in the past": the running slot may still be booked.
        && start.AddMinutes(rules.Grid) > now
        && (slot.Overrides.BookingHorizon || slot.Resource.BookingHorizonMinutes is not { } horizon || start <= now.AddMinutes(horizon))
        && BookingRules.IsOnSlotBoundary(start, rules.Grid)
        // The end can miss the slot grid after midnight if the grid does not divide a day (e.g. 50 minutes).
        && BookingRules.IsOnSlotBoundary(end, rules.Grid)
        && (end - start).TotalMinutes % rules.Step == 0
        && (slot.Overrides.MinimumDuration || (end - start).TotalMinutes >= rules.MinDuration)
        && slot.Schedules.Any(s => BookingRules.FitsOpeningHours(rules.EndRule, s, start, end))
        && BookingConflicts.Check(slot.Resource.Instances, start, end, slot.Booked).Count == 0
        && (slot.Overrides.Buffers
            || BookingConflicts.CheckBuffers(slot.Resource.Instances, slot.Resource.BufferBeforeMinutes, slot.Resource.BufferAfterMinutes, start, end,
                slot.Booked).Count == 0);

    private static IEnumerable<ResourceOptionValue> Values(ResourceOptionValue? value) => value is null ? [] : [value];

    private static int Lcm(int a, int b) => a / Gcd(a, b) * b;

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}
