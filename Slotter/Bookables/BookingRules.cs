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
    ShorterThanMinimum,
    OutsideOpeningHours,
    MaterialRequired,
    MaterialUnknown,
}

/// <summary>A user taking part in a booking request.</summary>
/// <param name="RoleIds">Ids of all roles the user holds.</param>
/// <param name="MayBookForOthers">Holds the permission "book for others" (implicit for administrators).</param>
public sealed record BookingParty(string UserId, IReadOnlySet<string> RoleIds, bool IsAdministrator, bool MayBookForOthers);

/// <summary>
/// Checks a booking request against the rules of a resource. Pure: the caller supplies roles and schedules.
/// Times are local wall-clock times of the installation time zone.
/// </summary>
public static class BookingRules
{
    /// <summary>True if a booking may be made for <paramref name="user"/> (booking access).</summary>
    public static bool HasAccess(Resource resource, BookingParty user) =>
        resource.BookableByAll || user.IsAdministrator || resource.RoleIds(ResourceRoleKind.Access).Any(user.RoleIds.Contains);

    /// <summary>True if <paramref name="user"/> may book the resource themselves (access is checked separately).</summary>
    public static bool MayBookSelf(Resource resource, BookingParty user) =>
        user.IsAdministrator || resource.SelfBookingEveryone || resource.RoleIds(ResourceRoleKind.SelfBooking).Any(user.RoleIds.Contains);

    /// <summary>Ids of the schedules that apply to <paramref name="user"/>: default first, then role schedules.</summary>
    public static List<int> ApplicableScheduleIds(Resource resource, BookingParty user)
    {
        var ids = new List<int> { resource.DefaultScheduleId };
        ids.AddRange(resource.RoleSchedules.Where(rs => user.RoleIds.Contains(rs.RoleId)).Select(rs => rs.ScheduleId));
        return ids.Distinct().ToList();
    }

    /// <summary>
    /// Every violated rule for a booking by <paramref name="booker"/> for <paramref name="target"/> (same user = self-booking).
    /// <paramref name="schedules"/> must contain the applicable schedules with their parent chains loaded.
    /// </summary>
    public static List<BookingViolation> Check(
        Resource resource,
        BookingParty booker,
        BookingParty target,
        DateTime start,
        DateTime end,
        int? materialId,
        IReadOnlyDictionary<int, OpeningHoursSchedule> schedules)
    {
        var violations = new List<BookingViolation>();

        var forOther = booker.UserId != target.UserId;
        if (forOther && !(booker.IsAdministrator || booker.MayBookForOthers))
        {
            violations.Add(BookingViolation.NotAllowedForOthers);
        }

        if (!HasAccess(resource, target))
        {
            violations.Add(BookingViolation.NoAccess);
        }
        else if (!forOther && !MayBookSelf(resource, target))
        {
            violations.Add(BookingViolation.SelfBookingNotAllowed);
        }

        if (end <= start)
        {
            violations.Add(BookingViolation.InvalidInterval);
        }
        else
        {
            if (!IsOnSlotBoundary(start, resource.SlotMinutes) || !IsOnSlotBoundary(end, resource.SlotMinutes))
            {
                violations.Add(BookingViolation.NotOnSlotBoundary);
            }

            if ((end - start).TotalMinutes < resource.EffectiveMinDurationMinutes)
            {
                violations.Add(BookingViolation.ShorterThanMinimum);
            }

            var applicable = ApplicableScheduleIds(resource, target)
                .Select(id => schedules.GetValueOrDefault(id))
                .OfType<OpeningHoursSchedule>();
            if (!applicable.Any(s => FitsOpeningHours(resource.EndRule, s, start, end)))
            {
                violations.Add(BookingViolation.OutsideOpeningHours);
            }
        }

        if (materialId is { } id)
        {
            if (resource.Materials.All(m => m.Id != id))
            {
                violations.Add(BookingViolation.MaterialUnknown);
            }
        }
        else if (resource.MaterialRequired)
        {
            violations.Add(BookingViolation.MaterialRequired);
        }

        return violations;
    }

    /// <summary>True if [<paramref name="start"/>, <paramref name="end"/>) satisfies <paramref name="rule"/> for one schedule.</summary>
    public static bool FitsOpeningHours(EndRule rule, OpeningHoursSchedule schedule, DateTime start, DateTime end) => rule switch
    {
        EndRule.WithinOpeningHours => OpeningHoursCalculator.IsWithinOpeningHours(schedule, start, end),
        EndRule.EndMayExceed => end > start && StartsInOpenWindow(schedule, start),
        EndRule.EndInLaterOpening => end > start && StartsInOpenWindow(schedule, start) && EndsInOpenWindow(schedule, end),
        _ => false,
    };

    private static bool IsOnSlotBoundary(DateTime time, int slotMinutes) =>
        time.Second == 0 && time.Millisecond == 0 && time.Ticks % TimeSpan.TicksPerMinute == 0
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
