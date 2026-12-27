namespace Slotter.Events;

/// <summary>Unit of the deadline of a minimum number of participants.</summary>
public enum EventLeadUnit
{
    Minutes,
    Hours,
    Days,
}

/// <summary>Deadline of a minimum number of participants: <see cref="Amount"/> <see cref="Unit"/>s before the start.</summary>
public sealed record EventLead(int Amount, EventLeadUnit Unit)
{
    public const int MaxAmount = 999;

    public TimeSpan Duration => Unit switch
    {
        EventLeadUnit.Days => TimeSpan.FromDays(Amount),
        EventLeadUnit.Hours => TimeSpan.FromHours(Amount),
        _ => TimeSpan.FromMinutes(Amount),
    };
}

/// <summary>Rules of the minimum number of participants (spec event-minimum-participants); free of EF Core and UI.</summary>
public static class EventMinimum
{
    /// <summary>Highest minimum: one less than the places, one less than <see cref="Event.MaxPlaces"/> without places.</summary>
    public static int Max(int? places) => (places ?? Event.MaxPlaces) - 1;

    /// <summary>
    /// The local time after which the event is cancelled if it has fewer participants than the minimum. <paramref name="start"/> is local
    /// wall-clock time in <paramref name="zone"/>; see <see cref="DeadlineUtc"/>.
    /// </summary>
    public static DateTime Deadline(DateTime start, EventLead lead, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(DeadlineUtc(start, lead, zone), zone);

    /// <summary>
    /// The deadline in UTC. Days count on the wall clock (2 days before Friday 14:00 is Wednesday 14:00 also across a daylight saving
    /// switch); minutes and hours count real time.
    /// </summary>
    public static DateTime DeadlineUtc(DateTime start, EventLead lead, TimeZoneInfo zone) => lead.Unit == EventLeadUnit.Days
        ? ToUtc(start.AddDays(-lead.Amount), zone)
        : ToUtc(start, zone) - lead.Duration;

    /// <summary>Field problems of minimum and deadline; none without minimum. Needs no database.</summary>
    public static List<EventProblem> Validate(int? minimum, EventLead? lead, int? places)
    {
        var problems = new List<EventProblem>();
        if (minimum is not { } min)
        {
            return problems;
        }

        if (min < 1 || min > Max(places))
        {
            problems.Add(new(EventProblemCode.MinimumOutOfRange, EventFields.Minimum, Count: Max(places)));
        }

        if (lead is null)
        {
            problems.Add(new(EventProblemCode.DeadlineRequired, EventFields.MinimumLead));
        }
        else if (lead.Amount is < 1 or > EventLead.MaxAmount || !Enum.IsDefined(lead.Unit))
        {
            problems.Add(new(EventProblemCode.DeadlineOutOfRange, EventFields.MinimumLead));
        }

        return problems;
    }

    /// <summary>True if the minimum is checked at <paramref name="utcNow"/>: the event has a minimum, its deadline is reached and it has not started.</summary>
    public static bool IsDue(DateTime start, int? minimum, EventLead? lead, DateTime utcNow, TimeZoneInfo zone) =>
        minimum is not null && lead is not null && DeadlineUtc(start, lead, zone) <= utcNow && utcNow < ToUtc(start, zone);

    /// <summary>Whether the deadline of a set or changed minimum lies in the past; removing or keeping the minimum is always allowed.</summary>
    public static bool DeadlinePassed(DateTime start, int? minimum, EventLead? lead, int? storedMinimum, EventLead? storedLead, DateTime utcNow,
        TimeZoneInfo zone) =>
        minimum is not null && lead is not null && (minimum != storedMinimum || lead != storedLead) && DeadlineUtc(start, lead, zone) <= utcNow;

    /// <summary>A local wall-clock time as UTC; a time in a daylight saving gap counts as the first valid time after it.</summary>
    private static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        var time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(time))
        {
            time = time.AddMinutes(15);
        }

        return TimeZoneInfo.ConvertTimeToUtc(time, zone);
    }
}
