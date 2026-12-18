using Slotter.OpeningHours;

namespace Slotter.Bookings;

public enum CalendarEntryKind
{
    /// <summary>Booking of another user; shown without details unless <see cref="CalendarEntry.UserName"/> is set.</summary>
    Booking,

    /// <summary>Booking for the viewer.</summary>
    OwnBooking,

    /// <summary>One blocked instance of a blocked time.</summary>
    Blocked,

    /// <summary>Booking of an event.</summary>
    Event,
}

/// <summary>
/// One bar in the calendar (local times, end exclusive, clipped to the shown hours).
/// <see cref="BookingId"/> is set only for own bookings and for viewers who may see every booking; <see cref="UserName"/> only for
/// the latter. Bookings of other users carry no personal data otherwise.
/// </summary>
/// <param name="Blocked">For blocked times: number of blocked instances, with <see cref="Instances"/> of the resource.</param>
/// <param name="Key">Same for all entries of one booking, event or blocked time; used to highlight related entries.</param>
/// <param name="TimeStart">Start for the label, clipped to the day only; null: <paramref name="Start"/>.</param>
/// <param name="TimeEnd">End for the label, clipped to the day only; null: <paramref name="End"/>.</param>
public sealed record CalendarEntry(DateTime Start, DateTime End, CalendarEntryKind Kind, int? BookingId = null, string? UserName = null,
    string? Reason = null, int Blocked = 0, int Instances = 0, string? EventName = null, int? EventId = null, string? Key = null,
    DateTime? TimeStart = null, DateTime? TimeEnd = null)
{
    public DateTime LabelStart => TimeStart ?? Start;

    public DateTime LabelEnd => TimeEnd ?? End;
}

/// <summary>A resource in the calendar.</summary>
/// <param name="Rows">Rows with entries; empty rows only for a resource with one instance and no entry.</param>
/// <param name="FreeRow">The resource gets an extra free row (several instances, more instances than rows with entries).</param>
/// <param name="CanBook">The viewer may book the resource for themselves.</param>
/// <param name="Closed">Periods of the shown range outside the opening hours that apply to the viewer.</param>
/// <param name="Slots">Slot starts of the resource's grid within the shown range; empty unless <paramref name="CanBook"/>.</param>
/// <param name="FreeSlots">Per entry of <paramref name="Slots"/>: open, not ended and with a free instance.</param>
/// <param name="Highlights">Open hours of the resource's schedules that have a colour, for any role.</param>
public sealed record CalendarResource(
    int Id,
    string Name,
    int? GroupId,
    string? Group,
    int Instances,
    int SlotMinutes,
    int MinDurationMinutes,
    bool CanBook,
    IReadOnlyList<IReadOnlyList<CalendarEntry>> Rows,
    bool FreeRow,
    IReadOnlyList<(DateTime Start, DateTime End)> Closed,
    IReadOnlyList<DateTime> Slots,
    IReadOnlyList<bool> FreeSlots,
    IReadOnlyList<CalendarHighlight> Highlights);

/// <summary>Open hours of one coloured schedule within the shown range.</summary>
public sealed record CalendarHighlight(DateTime Start, DateTime End, string Schedule, ScheduleColor Color);

/// <summary>A coloured schedule with its effective windows on one day.</summary>
public sealed record ColoredWindows(string Schedule, ScheduleColor Color, IReadOnlyList<TimeWindow> Windows);

/// <summary>A day of the calendar. <see cref="From"/> equals <see cref="To"/> if no resource opens and nothing is booked.</summary>
public sealed record CalendarDay(DateTime Date, DateTime From, DateTime To, IReadOnlyList<CalendarResource> Resources)
{
    public bool IsEmpty => From >= To;

    public double Minutes => (To - From).TotalMinutes;
}

/// <summary>Layout and slot rules of the calendar. Pure: the caller supplies entries, windows and bookings.</summary>
public static class CalendarLayout
{
    /// <summary>
    /// Places entries on as few rows as possible (greedy interval partitioning: by start, longer first; first row whose last entry
    /// ended at or before the start). The number of rows equals the largest number of entries at one moment.
    /// </summary>
    public static List<List<CalendarEntry>> Assign(IEnumerable<CalendarEntry> entries)
    {
        var rows = new List<List<CalendarEntry>>();
        foreach (var entry in entries.OrderBy(e => e.Start).ThenByDescending(e => e.End))
        {
            var row = rows.FirstOrDefault(r => r[^1].End <= entry.Start);
            if (row is null)
            {
                rows.Add(row = []);
            }

            row.Add(entry);
        }

        return rows;
    }

    /// <summary>
    /// Rows of a resource and whether it gets a free row: with one instance a single row (also without entries) and no free row;
    /// with several instances the rows with entries and a free row only while they are fewer than the instances.
    /// Bookings are placed first (<see cref="Assign"/>). A blocked instance goes to the first row that is free during it, else to a
    /// new row while there are fewer rows than instances, else on top of the row with the fewest blocked entries at that time
    /// (a booking kept despite the blocked time).
    /// Within a row blocked entries come first, so that bookings are drawn over them.
    /// No free row if blocked times together block every instance at one moment: the rows of the blocked instances stay
    /// selectable outside them.
    /// </summary>
    public static (List<List<CalendarEntry>> Rows, bool FreeRow) Rows(int instances, IEnumerable<CalendarEntry> entries)
    {
        var list = entries.ToList();
        var rows = Assign(list.Where(e => e.Kind != CalendarEntryKind.Blocked));
        foreach (var blocked in list.Where(e => e.Kind == CalendarEntryKind.Blocked).OrderBy(e => e.Start).ThenByDescending(e => e.End))
        {
            var row = rows.FirstOrDefault(r => r.All(e => e.End <= blocked.Start || blocked.End <= e.Start));
            if (row is null && rows.Count < Math.Max(1, instances))
            {
                rows.Add(row = []);
            }

            row ??= rows.MinBy(r => r.Count(e => e.Kind == CalendarEntryKind.Blocked && e.Start < blocked.End && blocked.Start < e.End))!;
            row.Add(blocked);
        }

        rows = rows.Select(r => r.OrderBy(e => e.Kind == CalendarEntryKind.Blocked ? 0 : 1).ThenBy(e => e.Start).ToList()).ToList();
        if (instances <= 1)
        {
            if (rows.Count == 0)
            {
                rows.Add([]);
            }

            return (rows, false);
        }

        return (rows, rows.Count < instances && MaxOverlap(list.Where(e => e.Kind == CalendarEntryKind.Blocked)) < instances);
    }

    /// <summary>Largest number of <paramref name="entries"/> at one moment (end exclusive).</summary>
    private static int MaxOverlap(IEnumerable<CalendarEntry> entries)
    {
        var max = 0;
        var open = 0;
        foreach (var (_, delta) in entries.SelectMany(e => new[] { (e.Start, 1), (e.End, -1) }).OrderBy(p => p.Item1).ThenBy(p => p.Item2))
        {
            open += delta;
            max = Math.Max(max, open);
        }

        return max;
    }

    /// <summary>
    /// Shown range of <paramref name="day"/>: full hours from the earliest opening to the latest closing in <paramref name="windows"/>,
    /// extended only to <paramref name="bookings"/> entirely outside that span (clipped to the day); bookings reaching beyond it are cut.
    /// Without windows the range spans the bookings. Empty range (From = To = day) without windows and bookings.
    /// </summary>
    public static (DateTime From, DateTime To) Range(DateTime day, IEnumerable<TimeWindow> windows,
        IEnumerable<(DateTime Start, DateTime End)> bookings)
    {
        day = day.Date;
        var dayEnd = day.AddDays(1);
        var starts = new List<DateTime>();
        var ends = new List<DateTime>();
        foreach (var w in windows)
        {
            starts.Add(day.AddMinutes(w.StartMinute));
            ends.Add(day.AddMinutes(w.EndMinute));
        }

        var hasWindows = starts.Count > 0;
        var (openFrom, openTo) = hasWindows ? (starts.Min(), ends.Max()) : (day, day);
        foreach (var (start, end) in bookings)
        {
            if (start < dayEnd && day < end && (!hasWindows || end <= openFrom || openTo <= start))
            {
                starts.Add(start < day ? day : start);
                ends.Add(end > dayEnd ? dayEnd : end);
            }
        }

        if (starts.Count == 0)
        {
            return (day, day);
        }

        var from = starts.Min();
        var to = ends.Max();
        from = from.Date.AddHours(from.Hour);
        to = to == to.Date.AddHours(to.Hour) ? to : to.Date.AddHours(to.Hour + 1);
        return (from, to > dayEnd ? dayEnd : to);
    }

    /// <summary>The windows of each coloured schedule on <paramref name="from"/>'s day, clipped to <paramref name="from"/>–<paramref name="to"/>.</summary>
    public static List<CalendarHighlight> Highlights(DateTime from, DateTime to, IEnumerable<ColoredWindows> schedules)
    {
        var day = from.Date;
        var result = new List<CalendarHighlight>();
        foreach (var schedule in schedules)
        {
            foreach (var w in schedule.Windows)
            {
                var start = day.AddMinutes(w.StartMinute);
                var end = day.AddMinutes(w.EndMinute);
                start = start < from ? from : start;
                end = end > to ? to : end;
                if (start < end)
                {
                    result.Add(new CalendarHighlight(start, end, schedule.Schedule, schedule.Color));
                }
            }
        }

        return result;
    }

    /// <summary>Coloured schedules of <paramref name="days"/>, each once, sorted by name.</summary>
    public static List<(string Schedule, ScheduleColor Color)> Legend(IEnumerable<CalendarDay> days) =>
        days.SelectMany(d => d.Resources).SelectMany(r => r.Highlights).Select(h => (h.Schedule, h.Color)).Distinct()
            .OrderBy(x => x.Schedule, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>Kinds of entries in <paramref name="days"/>, in legend order: own booking, booked, event, blocked.</summary>
    public static List<CalendarEntryKind> EntryKinds(IEnumerable<CalendarDay> days)
    {
        var present = days.SelectMany(d => d.Resources).SelectMany(r => r.Rows).SelectMany(r => r).Select(e => e.Kind).ToHashSet();
        return new[] { CalendarEntryKind.OwnBooking, CalendarEntryKind.Booking, CalendarEntryKind.Event, CalendarEntryKind.Blocked }
            .Where(present.Contains).ToList();
    }

    /// <summary>Names of the coloured schedules open at <paramref name="slot"/>, for the slot's tooltip.</summary>
    public static string? SlotSchedules(CalendarResource resource, DateTime slot) =>
        string.Join(", ", resource.Highlights.Where(h => h.Start <= slot && slot < h.End).Select(h => h.Schedule).Distinct()) is { Length: > 0 } names
            ? names
            : null;

    /// <summary>Periods of [<paramref name="from"/>, <paramref name="to"/>) not covered by <paramref name="open"/> (normalized windows of the day).</summary>
    public static List<(DateTime Start, DateTime End)> Closed(DateTime from, DateTime to, IReadOnlyList<TimeWindow> open)
    {
        var day = from.Date;
        var result = new List<(DateTime, DateTime)>();
        var cursor = from;
        foreach (var w in open)
        {
            var start = day.AddMinutes(w.StartMinute);
            var end = day.AddMinutes(w.EndMinute);
            if (end <= cursor || start >= to)
            {
                continue;
            }

            if (start > cursor)
            {
                result.Add((cursor, start));
            }

            cursor = end > cursor ? end : cursor;
        }

        if (cursor < to)
        {
            result.Add((cursor, to));
        }

        return result;
    }

    /// <summary>Slot starts on the grid of <paramref name="slotMinutes"/> whose slot lies within [<paramref name="from"/>, <paramref name="to"/>).</summary>
    public static List<DateTime> Slots(DateTime from, DateTime to, int slotMinutes)
    {
        var day = from.Date;
        var minute = (int)(from - day).TotalMinutes;
        var first = (minute + slotMinutes - 1) / slotMinutes * slotMinutes;
        var result = new List<DateTime>();
        for (var start = day.AddMinutes(first); start.AddMinutes(slotMinutes) <= to; start = start.AddMinutes(slotMinutes))
        {
            result.Add(start);
        }

        return result;
    }

    /// <summary>
    /// A slot is free if it lies in one of <paramref name="open"/> (normalized windows of the day), has not ended at
    /// <paramref name="now"/> (the running slot is free) and leaves an instance free (see <see cref="BookingConflicts"/>).
    /// </summary>
    public static bool IsFree(DateTime start, int slotMinutes, int instances, IReadOnlyList<TimeWindow> open,
        IReadOnlyList<BookedInterval> booked, DateTime now)
    {
        var end = start.AddMinutes(slotMinutes);
        var startMinute = (int)(start - start.Date).TotalMinutes;
        var endMinute = startMinute + slotMinutes;
        return end > now
               && open.Any(w => w.Contains(startMinute, endMinute))
               && BookingConflicts.Check(instances, start, end, booked).Count == 0;
    }

    /// <summary>
    /// The interval booked by selecting the slots <paramref name="first"/> to <paramref name="last"/> (indexes into
    /// <see cref="CalendarResource.Slots"/>, any order): from the earlier slot to the end of the later one, extended to the minimum
    /// duration. Null if an index is out of range or a covered slot, including the extension, is not free.
    /// </summary>
    public static (DateTime Start, DateTime End)? Selection(CalendarResource resource, int first, int last)
    {
        var (a, b) = first <= last ? (first, last) : (last, first);
        if (!resource.CanBook || a < 0 || b >= resource.Slots.Count)
        {
            return null;
        }

        b = Math.Max(b, a + MinSlots(resource) - 1);
        if (b >= resource.Slots.Count)
        {
            return null;
        }

        for (var i = a; i <= b; i++)
        {
            if (!resource.FreeSlots[i])
            {
                return null;
            }
        }

        return (resource.Slots[a], resource.Slots[b].AddMinutes(resource.SlotMinutes));
    }

    /// <summary>Number of slots that cover the minimum duration (at least 1).</summary>
    public static int MinSlots(CalendarResource resource) =>
        Math.Max(1, (resource.MinDurationMinutes + resource.SlotMinutes - 1) / resource.SlotMinutes);
}
