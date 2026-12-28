using Slotter.Localization;
using Slotter.OpeningHours;

namespace Slotter.Bookables;

/// <summary>Rule a booking request violates. UI text from resx <c>Booking_Violation_{name}</c>.</summary>
public enum BookingViolation
{
    InvalidInterval,
    NotAllowedForOthers,
    NoAccess,
    SelfBookingNotAllowed,
    NotOnSlotBoundary,
    DurationNotMultipleOfStep,
    ShorterThanMinimum,
    OutsideOpeningHours,
    OptionRequired,
    OptionUnknown,
    OptionValueTwice,
    OptionValueNoPermission,
    UserNotFound,
    NotBookable,
}

/// <summary>
/// A violated rule. <see cref="Subject"/> names the option or value for option violations, otherwise null.
/// <see cref="Warning"/>: the booking user may override the rule; the booking can still be saved.
/// </summary>
public sealed record BookingIssue(BookingViolation Violation, string? Subject = null, bool Warning = false);

/// <summary>
/// The rules of a booking with the selected option values: start and end on <see cref="Grid"/> (the resource's slot length), duration a
/// multiple of <see cref="Step"/>, at least <see cref="MinDuration"/>, <see cref="EndRule"/> against the opening hours.
/// <see cref="Value"/>: the selected value with booking rules that replaced those of the resource, or null.
/// </summary>
public sealed record BookingRuleSet(int Grid, int Step, int MinDuration, EndRule EndRule, ResourceOptionValue? Value);

/// <summary>A user taking part in a booking request. Permission flags are only evaluated for the booking user.</summary>
/// <param name="RoleIds">Ids of all roles the user holds.</param>
/// <param name="MayBookSelf">Holds "book resources".</param>
/// <param name="MayBookForOthers">Holds "book for others".</param>
/// <param name="MayBookWithoutAccess">Holds "book without access".</param>
/// <param name="MayIgnoreBuffers">Holds "ignore buffer times".</param>
/// <param name="MayIgnoreMinimumDuration">Holds "ignore minimum duration".</param>
/// <param name="MayIgnoreBookingHorizon">Holds "ignore booking horizon".</param>
public sealed record BookingParty(
    string UserId,
    IReadOnlySet<string> RoleIds,
    bool IsAdministrator,
    bool MayBookSelf = false,
    bool MayBookForOthers = false,
    bool MayBookWithoutAccess = false,
    bool MayIgnoreBuffers = false,
    bool MayIgnoreMinimumDuration = false,
    bool MayIgnoreBookingHorizon = false)
{
    /// <summary>Buffer violations are only warnings.</summary>
    public bool IgnoresBuffers => IsAdministrator || MayIgnoreBuffers;

    /// <summary>Minimum duration violations are only warnings.</summary>
    public bool IgnoresMinimumDuration => IsAdministrator || MayIgnoreMinimumDuration;

    /// <summary>A start beyond the booking horizon is only a warning.</summary>
    public bool IgnoresBookingHorizon => IsAdministrator || MayIgnoreBookingHorizon;

    /// <summary>Latest start <paramref name="resource"/> allows for this booking user at <paramref name="now"/>; null = no limit.</summary>
    public DateTime? LatestStart(Resource resource, DateTime now) =>
        IgnoresBookingHorizon ? null : resource.LatestStart(now);
}

/// <summary>
/// Checks a booking request against the rules of a resource. Pure: the caller supplies roles and schedules.
/// Times are local wall-clock times of the installation time zone.
/// </summary>
public static class BookingRules
{
    /// <summary>True if a booking may be made for <paramref name="user"/> (booking access).</summary>
    public static bool HasAccess(Resource resource, BookingParty user) =>
        resource.BookableByAll || user.IsAdministrator || resource.AccessRoleIds.Any(user.RoleIds.Contains);

    /// <summary>True if <paramref name="user"/> may use <paramref name="value"/> (access to the resource is checked separately).</summary>
    public static bool MayUse(ResourceOptionValue value, BookingParty user) =>
        value.UsableByAll || user.IsAdministrator || value.Roles.Any(r => user.RoleIds.Contains(r.RoleId));

    /// <summary>Ids of the schedules that apply to <paramref name="user"/>: default first, then role schedules.</summary>
    public static List<int> ApplicableScheduleIds(Resource resource, BookingParty user)
    {
        var ids = new List<int> { resource.DefaultScheduleId };
        ids.AddRange(resource.RoleSchedules.Where(rs => user.RoleIds.Contains(rs.RoleId)).Select(rs => rs.ScheduleId));
        return ids.Distinct().ToList();
    }

    /// <summary>
    /// Rules of a booking of <paramref name="resource"/> with <paramref name="values"/>: the first value with booking rules replaces the
    /// slot length as duration step, the minimum duration (empty: one step if the value sets a slot length) and the end rule; settings it
    /// leaves empty come from the resource. A resource has at most one option with booking rules (see <see cref="ResourceRules"/>).
    /// </summary>
    public static BookingRuleSet Effective(Resource resource, IEnumerable<ResourceOptionValue> values)
    {
        var value = values.FirstOrDefault(v => v.HasBookingRules);
        if (value is null)
        {
            return new(resource.SlotMinutes, resource.SlotMinutes, resource.EffectiveMinDurationMinutes, resource.EndRule, null);
        }

        var step = value.SlotMinutes ?? resource.SlotMinutes;
        var min = value.MinDurationMinutes ?? value.SlotMinutes ?? resource.EffectiveMinDurationMinutes;
        return new(resource.SlotMinutes, step, min, value.EndRule ?? resource.EndRule, value);
    }

    /// <summary>
    /// Every violated rule for a booking by <paramref name="booker"/> for <paramref name="target"/> (same user = self-booking).
    /// <paramref name="resource"/> must have its options with values and value roles loaded;
    /// <paramref name="schedules"/> must contain the applicable schedules with their parent chains loaded.
    /// </summary>
    public static List<BookingIssue> Check(
        Resource resource,
        BookingParty booker,
        BookingParty target,
        DateTime start,
        DateTime end,
        IReadOnlyCollection<int> valueIds,
        IReadOnlyDictionary<int, OpeningHoursSchedule> schedules)
    {
        if (!resource.IsBookable)
        {
            return [new(BookingViolation.NotBookable)];
        }

        var violations = new List<BookingIssue>();

        var forOther = booker.UserId != target.UserId;
        var mayBookForOthers = booker.IsAdministrator || booker.MayBookForOthers;
        if (forOther && !mayBookForOthers)
        {
            violations.Add(new(BookingViolation.NotAllowedForOthers));
        }

        // "Book without access" only applies together with "book for others" and never to oneself.
        var overrideAccess = forOther && mayBookForOthers && (booker.IsAdministrator || booker.MayBookWithoutAccess);
        if (!overrideAccess && !HasAccess(resource, target))
        {
            violations.Add(new(BookingViolation.NoAccess));
        }
        else if (!forOther && !(target.IsAdministrator || target.MayBookSelf))
        {
            violations.Add(new(BookingViolation.SelfBookingNotAllowed));
        }

        if (end <= start)
        {
            violations.Add(new(BookingViolation.InvalidInterval));
        }
        else
        {
            var rules = Effective(resource, SelectedValues(resource, valueIds));
            if (!IsOnSlotBoundary(start, rules.Grid) || !IsOnSlotBoundary(end, rules.Grid))
            {
                violations.Add(new(BookingViolation.NotOnSlotBoundary));
            }

            if (rules.Value?.SlotMinutes is not null && (end - start).Ticks % TimeSpan.FromMinutes(rules.Step).Ticks != 0)
            {
                violations.Add(new(BookingViolation.DurationNotMultipleOfStep, rules.Value.LocalName()));
            }

            if ((end - start).TotalMinutes < rules.MinDuration)
            {
                violations.Add(new(BookingViolation.ShorterThanMinimum, Warning: booker.IgnoresMinimumDuration));
            }

            var applicable = ApplicableScheduleIds(resource, target)
                .Select(id => schedules.GetValueOrDefault(id))
                .OfType<OpeningHoursSchedule>();
            if (!applicable.Any(s => FitsOpeningHours(rules.EndRule, s, start, end)))
            {
                violations.Add(new(BookingViolation.OutsideOpeningHours));
            }
        }

        CheckOptions(resource, target, valueIds, overrideAccess, violations);
        return violations;
    }

    /// <summary>The values of <paramref name="resource"/>'s options with the given ids; unknown ids are skipped.</summary>
    public static List<ResourceOptionValue> SelectedValues(Resource resource, IEnumerable<int> valueIds)
    {
        var ids = valueIds.ToHashSet();
        return resource.Options
            .SelectMany(a => a.Option?.Values ?? [])
            .Where(v => ids.Contains(v.Id))
            .ToList();
    }

    private static void CheckOptions(
        Resource resource, BookingParty target, IReadOnlyCollection<int> valueIds, bool overrideAccess, List<BookingIssue> violations)
    {
        var selected = SelectedValues(resource, valueIds);
        if (selected.Count != valueIds.Distinct().Count())
        {
            violations.Add(new(BookingViolation.OptionUnknown));
        }

        foreach (var assignment in resource.Options.Where(a => a.Option is not null))
        {
            var option = assignment.Option!;
            var count = selected.Count(v => v.OptionId == option.Id);
            if (count > 1)
            {
                violations.Add(new(BookingViolation.OptionValueTwice, option.LocalName()));
            }
            else if (count == 0 && assignment.Required)
            {
                violations.Add(new(BookingViolation.OptionRequired, option.LocalName()));
            }
        }

        if (!overrideAccess)
        {
            violations.AddRange(selected
                .Where(v => !MayUse(v, target))
                .Select(v => new BookingIssue(BookingViolation.OptionValueNoPermission, v.LocalName())));
        }
    }

    /// <summary>True if [<paramref name="start"/>, <paramref name="end"/>) satisfies <paramref name="rule"/> for one schedule.</summary>
    public static bool FitsOpeningHours(EndRule rule, OpeningHoursSchedule schedule, DateTime start, DateTime end) => rule switch
    {
        EndRule.WithinOpeningHours => OpeningHoursCalculator.IsWithinOpeningHours(schedule, start, end),
        EndRule.EndMayExceed => end > start && StartsInOpenWindow(schedule, start),
        EndRule.EndInLaterOpening => end > start && StartsInOpenWindow(schedule, start) && EndsInOpenWindow(schedule, end),
        _ => false,
    };

    public static bool IsOnSlotBoundary(DateTime time, int slotMinutes) =>
        time.Ticks % TimeSpan.TicksPerMinute == 0
        && (int)time.TimeOfDay.TotalMinutes % slotMinutes == 0;

    private static bool StartsInOpenWindow(OpeningHoursSchedule schedule, DateTime start)
    {
        var minute = (int)Math.Floor(start.TimeOfDay.TotalMinutes);
        var day = OpeningHoursCalculator.GetDay(schedule, DateOnly.FromDateTime(start));
        return day.Windows.Any(w => w.StartMinute <= minute && minute < w.EndMinute);
    }

    private static bool EndsInOpenWindow(OpeningHoursSchedule schedule, DateTime end)
    {
        var date = DateOnly.FromDateTime(end);
        var minute = (int)Math.Ceiling(end.TimeOfDay.TotalMinutes);
        if (minute == 0)
        {
            // Ending at midnight means ending at 24:00 of the previous day.
            date = date.AddDays(-1);
            minute = TimeWindow.MinutesPerDay;
        }

        var day = OpeningHoursCalculator.GetDay(schedule, date);
        return day.Windows.Any(w => w.StartMinute < minute && minute <= w.EndMinute);
    }
}
