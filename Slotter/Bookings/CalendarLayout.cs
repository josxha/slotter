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
}

/// <summary>
/// One bar in the calendar (local times, end exclusive, clipped to the shown day).
/// <see cref="BookingId"/> is set only for own bookings and for viewers who may see every booking; <see cref="UserName"/> only for
/// the latter. Bookings of other users carry no personal data otherwise.
/// </summary>
/// <param name="Blocked">For blocked times: number of blocked instances, with <see cref="Instances"/> of the resource.</param>
/// <param name="BufferFrom">For bookings: start of the buffer before (clipped like <see cref="Start"/>); equals <see cref="Start"/> without one.</param>
/// <param name="BufferTo">For bookings: end of the buffer after (clipped like <see cref="End"/>); equals <see cref="End"/> without one.</param>
public sealed record CalendarEntry(DateTime Start, DateTime End, CalendarEntryKind Kind, int? BookingId = null, string? UserName = null,
    string? Reason = null, int Blocked = 0, int Instances = 0, string? EventName = null, int? EventId = null, DateTime? BufferFrom = null,
    DateTime? BufferTo = null);

/// <summary>A resource in the calendar.</summary>
/// <param name="Rows">Rows with entries; empty rows only for a resource with one instance and no entry.</param>
/// <param name="FreeRowCount">Instances unused all day, shown on the extra free row; null if the resource has no free row (one instance,
/// or all instances blocked at one moment).</param>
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
    int? FreeRowCount,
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
    /// ended at or before the start). Bookings with buffers take their counting interval (<see cref="BookingConflicts.Counting"/>), so a
    /// drawn buffer never covers another booking of its row. The number of rows equals the largest number of entries at one moment.
    /// </summary>
    public static List<List<CalendarEntry>> Assign(IEnumerable<CalendarEntry> entries)
    {
        var rows = new List<List<CalendarEntry>>();
        foreach (var entry in entries.OrderBy(e => Span(e).Start).ThenByDescending(e => Span(e).End))
        {
            var row = rows.FirstOrDefault(r => Span(r[^1]).End <= Span(entry).Start);
            if (row is null)
            {
                rows.Add(row = []);
            }

            row.Add(entry);
        }

        return rows;
    }

    /// <summary>The interval an entry takes in its row: the counting interval of a booking with buffers, else start to end.</summary>
    private static BookedInterval Span(CalendarEntry entry)
    {
        var before = (int)(entry.Start - (entry.BufferFrom ?? entry.Start)).TotalMinutes;
        var after = (int)((entry.BufferTo ?? entry.End) - entry.End).TotalMinutes;
        return BookingConflicts.Counting(entry.Start, entry.End, before, after);
    }

    /// <summary>
    /// Rows of a resource and the count of its free row: with one instance a single row (also without entries) and no free row;
    /// with several instances the rows with entries and a free row counting the instances not needed by any entry (at least 0).
    /// Bookings are placed first (<see cref="Assign"/>). A blocked instance goes to the first row that is free during it, else to a
    /// new row while there are fewer rows than instances, else on top of the row with the fewest blocked entries at that time
    /// (a booking kept despite the blocked time).
    /// Within a row blocked entries come first, so that bookings are drawn over them.
    /// No free row if blocked times together block every instance at one moment: the rows of the blocked instances stay
    /// selectable outside them. Bookings alone keep the free row.
    /// </summary>
    public static (List<List<CalendarEntry>> Rows, int? FreeRowCount) Rows(int instances, IEnumerable<CalendarEntry> entries)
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

            return (rows, null);
        }

        if (MaxOverlap(list.Where(e => e.Kind == CalendarEntryKind.Blocked)) >= instances)
        {
            return (rows, null);
        }

        return (rows, Math.Max(0, instances - rows.Count));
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
    /// extended to <paramref name="bookings"/> (clipped to the day). Empty range (From = To = day) without windows and bookings.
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

        foreach (var (start, end) in bookings)
        {
            if (start < dayEnd && day < end)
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
    /// <paramref name="now"/> (the running slot is free) and leaves an instance free (see <see cref="BookingConflicts"/>), also once
    /// the buffers <paramref name="bufferBefore"/> and <paramref name="bufferAfter"/> count (pass 0 for a viewer who ignores them).
    /// </summary>
    public static bool IsFree(DateTime start, int slotMinutes, int instances, IReadOnlyList<TimeWindow> open,
        IReadOnlyList<BookedInterval> booked, DateTime now, int bufferBefore = 0, int bufferAfter = 0)
    {
        var end = start.AddMinutes(slotMinutes);
        var startMinute = (int)(start - start.Date).TotalMinutes;
        var endMinute = startMinute + slotMinutes;
        return end > now
               && open.Any(w => w.Contains(startMinute, endMinute))
               && BookingConflicts.Check(instances, start, end, booked).Count == 0
               && BookingConflicts.CheckBuffers(instances, bufferBefore, bufferAfter, start, end, booked).Count == 0;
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
