using Slotter.Localization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.Bookings;

/// <summary>The calendar of one day: all resources with bookings, blocked times, opening hours and free slots for the viewer.</summary>
public sealed class BookingCalendarService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ResourceService resources,
    PermissionStore permissions,
    OpeningHoursService openingHours,
    Events.EventRegistrationService registrations,
    LocalClock clock)
{
    private sealed record BookingRow(int ResourceId, int BookingId, DateTime Start, DateTime End, string? UserId, int? EventId);

    /// <summary>Resource groups that have resources, by name.</summary>
    public async Task<List<NamedItem<int>>> GetGroupsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var groups = (await db.ResourceGroups.AsNoTracking()
            .Where(g => db.Resources.Bookable().Any(r => r.GroupId == g.Id))
            .ToListAsync(ct))
            .Select(g => new NamedItem<int>(g.Id, g.LocalName()))
            .ToList();
        return groups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>All resources for the resource filter, by name.</summary>
    public async Task<List<NamedItem<int>>> GetResourcesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = (await db.Resources.AsNoTracking().Bookable().Select(r => new { r.Id, r.Name, r.Translations }).ToListAsync(ct))
            .Select(r => new NamedItem<int>(r.Id, Localized.LocalName(r.Name, r.Translations))).ToList();
        return list.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// The calendar of <paramref name="date"/> for <paramref name="actor"/>, limited to the resources of <paramref name="groupIds"/>
    /// together with <paramref name="resourceIds"/> (all resources if both are empty), sorted by group (no group last), then name. Bookings of other users carry the booking id and the
    /// user name only if the actor holds "view bookings" or is an administrator. Entries of events carry the event name for every
    /// actor, never the user name, and the event id only if the actor holds "manage events"; their bookings keep the booking id rule.
    /// </summary>
    public async Task<CalendarDay> GetDayAsync(ClaimsPrincipal actor, DateTime date, IReadOnlyCollection<int> groupIds,
        IReadOnlyCollection<int>? resourceIds = null, CancellationToken ct = default) =>
        (await GetDaysAsync(actor, [date.Date], new Filter(groupIds, resourceIds ?? []), onlyOpenDays: false, ct))[0];

    /// <summary>
    /// The days of the week of <paramref name="date"/> (from <paramref name="firstDayOfWeek"/>) on which a shown resource is open for
    /// any role or has a booking, with the same hours for all days. Rules as <see cref="GetDayAsync"/>.
    /// </summary>
    public Task<List<CalendarDay>> GetWeekAsync(ClaimsPrincipal actor, DateTime date, DayOfWeek firstDayOfWeek,
        IReadOnlyCollection<int> groupIds, IReadOnlyCollection<int>? resourceIds = null, CancellationToken ct = default)
    {
        var start = WeekStart(date, firstDayOfWeek);
        return GetDaysAsync(actor, Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToList(), new Filter(groupIds, resourceIds ?? []),
            onlyOpenDays: true, ct);
    }

    /// <summary>
    /// The nearest day after (<paramref name="step"/> 1) or before (-1) <paramref name="date"/>, within <paramref name="maxDays"/>, on
    /// which a shown resource (see <see cref="GetDayAsync"/>) is open for any role or has an uncancelled booking; null if there is none.
    /// </summary>
    public async Task<DateTime?> NextOpenDayAsync(DateTime date, int step, IReadOnlyCollection<int> groupIds,
        IReadOnlyCollection<int>? resourceIds = null, int maxDays = 366, CancellationToken ct = default)
    {
        if (step is not (1 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(step));
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await new Filter(groupIds, resourceIds ?? []).Apply(db.Resources.AsNoTracking())
            .ToListAsync(ct);
        var schedules = new List<OpeningHoursSchedule>();
        foreach (var scheduleId in list.SelectMany(AllScheduleIds).Distinct())
        {
            if (await openingHours.GetAsync(scheduleId, ct) is { } schedule)
            {
                schedules.Add(schedule);
            }
        }

        // Opening hours first (no query per day), then bookings only on the closed days before that day.
        var days = Enumerable.Range(1, maxDays).Select(i => date.Date.AddDays(i * step)).ToList();
        var open = days.Cast<DateTime?>()
            .FirstOrDefault(d => schedules.Any(s => OpeningHoursCalculator.GetDay(s, DateOnly.FromDateTime(d!.Value)).Windows.Count > 0));
        var closed = open is null ? days : days.TakeWhile(d => d != open).ToList();
        if (closed.Count == 0)
        {
            return open;
        }

        var (first, last) = step > 0 ? (closed[0], closed[^1].AddDays(1)) : (closed[^1], closed[0].AddDays(1));
        var ids = list.Select(r => r.Id).ToList();
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.ResourceId != null && ids.Contains(b.ResourceId.Value) && b.CancelledAt == null && b.Start < last && first < b.End)
            .Select(b => new { b.Start, End = b.ReturnedAt != null && b.ReturnedAt < b.End ? b.ReturnedAt.Value : b.End })
            .ToListAsync(ct);
        var booked = closed.Cast<DateTime?>().FirstOrDefault(d => bookings.Any(b => b.Start < d!.Value.AddDays(1) && d.Value < b.End));
        return booked ?? open;
    }

    /// <summary>True if a change of <paramref name="types"/> can change what a calendar shows.</summary>
    public static bool Affects(IReadOnlySet<Type> types) =>
        CalendarTypes.Any(types.Contains) || QueryCache.CachedTypes.Any(types.Contains);

    private static readonly Type[] CalendarTypes =
        // Not ApplicationUser: external sign-ins update the account each time; renamed users appear with the minute refresh.
        [typeof(Booking), typeof(BlockedTime), typeof(BlockedTimeResource),
         typeof(IdentityUserRole<string>), typeof(IdentityRoleClaim<string>), typeof(Events.Event)];

    private static IEnumerable<int> AllScheduleIds(Resource resource) =>
        resource.RoleSchedules.Select(rs => rs.ScheduleId).Prepend(resource.DefaultScheduleId).Distinct();

    /// <summary>First day of the week of <paramref name="date"/>.</summary>
    public static DateTime WeekStart(DateTime date, DayOfWeek firstDayOfWeek) =>
        date.Date.AddDays(-(((int)date.DayOfWeek - (int)firstDayOfWeek + 7) % 7));

    /// <summary>Resources of the groups together with the single resources; all resources if both are empty.</summary>
    private sealed record Filter(IReadOnlyCollection<int> GroupIds, IReadOnlyCollection<int> ResourceIds)
    {
        public IQueryable<Resource> Apply(IQueryable<Resource> query)
        {
            query = query.Bookable();
            if (GroupIds.Count == 0 && ResourceIds.Count == 0)
            {
                return query;
            }

            var groupIds = GroupIds.ToList();
            var resourceIds = ResourceIds.ToList();
            return query.Where(r => (r.GroupId != null && groupIds.Contains(r.GroupId.Value)) || resourceIds.Contains(r.Id));
        }
    }

    private async Task<List<CalendarDay>> GetDaysAsync(ClaimsPrincipal actor, IReadOnlyList<DateTime> days,
        Filter filter, bool onlyOpenDays, CancellationToken ct)
    {
        var first = days[0];
        var last = days[^1].AddDays(1);
        var userId = actor.UserId();
        var party = await resources.GetPartyAsync(userId, ct);
        var mayViewAll = party.IsAdministrator || await permissions.HasPermissionAsync(userId, Permissions.ViewBookings, ct);
        var mayBookSelf = party.IsAdministrator || party.MayBookSelf;
        var mayManageBlocks = party.IsAdministrator || await permissions.HasPermissionAsync(userId, Permissions.ManageBlockedTimes, ct);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await filter.Apply(db.Resources.AsNoTracking()).ToListAsync(ct);
        list = list
            .OrderBy(r => r.Group is null)
            .ThenBy(r => r.Group?.LocalName(), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.LocalName(), StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var ids = list.Select(r => r.Id).ToList();
        // Blocked members show in the rows of their set.
        var membersOf = (await db.Resources.AsNoTracking().IgnoreAutoIncludes().Where(r => r.SetId != null && ids.Contains(r.SetId.Value))
                .Select(r => new { r.Id, SetId = r.SetId!.Value }).ToListAsync(ct))
            .GroupBy(r => r.SetId).ToDictionary(g => g.Key, g => g.Select(r => r.Id).ToHashSet());
        var blockedIds = ids.Concat(membersOf.Values.SelectMany(m => m)).ToList();

        // A day around the range for buffers that reach into it.
        var (queryFirst, queryLast) = (first.AddMinutes(-Resource.MaxBufferMinutes), last.AddMinutes(Resource.MaxBufferMinutes));
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.ResourceId != null && ids.Contains(b.ResourceId.Value) && b.CancelledAt == null && b.Start < queryLast && queryFirst < b.End)
            .Select(b => new BookingRow(b.ResourceId!.Value, b.Id, b.Start, b.ReturnedAt != null && b.ReturnedAt < b.End ? b.ReturnedAt.Value : b.End,
                b.UserId, b.EventId))
            .ToListAsync(ct);
        var blocked = await db.BlockedTimes.AsNoTracking()
            .Include(b => b.Resources)
            .Where(b => b.Resources.Any(r => blockedIds.Contains(r.ResourceId)) && b.Start < last && (b.End == null || first < b.End))
            .ToListAsync(ct);
        var names = mayViewAll ? await NamesAsync(db, bookings.Where(b => b.EventId == null).Select(b => b.UserId), ct) : [];
        var eventIds = bookings.Select(b => b.EventId).Concat(blocked.Select(b => b.EventId)).OfType<int>().Distinct().ToList();
        var eventNames = eventIds.Count == 0
            ? []
            : await db.Events.AsNoTracking().Where(e => eventIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.LocalName(), ct);
        var viewableEvents = await registrations.ViewableAsync(userId, eventNames.Keys, ct);

        var schedules = new Dictionary<int, OpeningHoursSchedule?>();
        async Task<OpeningHoursSchedule?> ScheduleAsync(int scheduleId)
        {
            if (!schedules.TryGetValue(scheduleId, out var schedule))
            {
                schedules[scheduleId] = schedule = await openingHours.GetAsync(scheduleId, ct);
            }

            return schedule;
        }

        async Task<List<TimeWindow>> WindowsAsync(IEnumerable<int> scheduleIds, DateTime day)
        {
            var windows = new List<TimeWindow>();
            foreach (var scheduleId in scheduleIds)
            {
                if (await ScheduleAsync(scheduleId) is { } schedule)
                {
                    windows.AddRange(OpeningHoursCalculator.GetDay(schedule, DateOnly.FromDateTime(day)).Windows);
                }
            }

            return TimeWindow.Normalize(windows);
        }

        async Task<List<ColoredWindows>> ColoredAsync(Resource resource, DateTime day)
        {
            var result = new List<ColoredWindows>();
            foreach (var scheduleId in AllScheduleIds(resource))
            {
                if (await ScheduleAsync(scheduleId) is { Color: { } color } schedule)
                {
                    result.Add(new ColoredWindows(schedule.Name, color,
                        TimeWindow.Normalize(OpeningHoursCalculator.GetDay(schedule, DateOnly.FromDateTime(day)).Windows)));
                }
            }

            return result;
        }

        // Per day: opening hours for the viewer (free slots, shading) and for any role (shown days and hours).
        var shown = new List<(DateTime Day, Dictionary<int, List<TimeWindow>> Open, Dictionary<int, List<ColoredWindows>> Colored,
            DateTime From, DateTime To)>();
        foreach (var day in days)
        {
            var open = new Dictionary<int, List<TimeWindow>>();
            var colored = new Dictionary<int, List<ColoredWindows>>();
            var any = new List<TimeWindow>();
            foreach (var resource in list)
            {
                open[resource.Id] = await WindowsAsync(BookingRules.ApplicableScheduleIds(resource, party), day);
                colored[resource.Id] = await ColoredAsync(resource, day);
                any.AddRange(await WindowsAsync(AllScheduleIds(resource), day));
            }

            var (from, to) = CalendarLayout.Range(day, any, bookings.Where(b => b.Start < last && first < b.End).Select(b => (b.Start, b.End)));
            if (!onlyOpenDays || from < to)
            {
                shown.Add((day, open, colored, from, to));
            }
        }

        // The same hours for all days, so that the grids of a week line up.
        var ranges = shown.Where(d => d.From < d.To).ToList();
        var fromOffset = ranges.Count == 0 ? TimeSpan.Zero : ranges.Min(d => d.From - d.Day);
        var toOffset = ranges.Count == 0 ? TimeSpan.Zero : ranges.Max(d => d.To - d.Day);
        var now = clock.Now;
        var keys = new Dictionary<string, string>();
        return shown.Select(d => Day(d.Day, d.Day + fromOffset, d.Day + toOffset, d.Open, d.Colored)).ToList();

        // Keys only need to be equal within this response; ids would reveal more than the entries show.
        string KeyOf(string id) => keys.TryGetValue(id, out var key) ? key : keys[id] = $"k{keys.Count}";

        CalendarDay Day(DateTime day, DateTime from, DateTime to, Dictionary<int, List<TimeWindow>> open,
            Dictionary<int, List<ColoredWindows>> colored)
        {
            var dayEnd = day.AddDays(1);
            var dayBookings = bookings.Where(b => b.Start < dayEnd && day < b.End).ToList();
            var dayBlocked = blocked.Where(b => b.Start < dayEnd && (b.End == null || day < b.End)).ToList();
            var result = new List<CalendarResource>();
            foreach (var resource in list)
            {
                var entries = new List<CalendarEntry>();
                foreach (var b in dayBookings.Where(b => b.ResourceId == resource.Id))
                {
                    var own = b.UserId == userId;
                    var eventName = b.EventId is { } eventId ? eventNames.GetValueOrDefault(eventId) : null;
                    var kind = b.EventId is not null ? CalendarEntryKind.Event : own ? CalendarEntryKind.OwnBooking : CalendarEntryKind.Booking;
                    entries.Add(new CalendarEntry(Clip(b.Start, from, to), Clip(b.End, from, to), kind,
                        BookingId: own || mayViewAll ? b.BookingId : null,
                        UserName: mayViewAll && b.EventId is null ? Name(names, b.UserId) : null,
                        EventName: eventName,
                        EventId: b.EventId is { } e && viewableEvents.Contains(e) ? e : null,
                        BufferFrom: Clip(b.Start.AddMinutes(-resource.BufferBeforeMinutes), from, to),
                        BufferTo: Clip(b.End.AddMinutes(resource.BufferAfterMinutes), from, to),
                        Key: KeyOf(b.EventId is { } k ? $"e{k}" : $"b{b.BookingId}"))
                    {
                        LabelStart = Clip(b.Start, day, dayEnd), LabelEnd = Clip(b.End, day, dayEnd),
                    });
                }

                var members = membersOf.GetValueOrDefault(resource.Id) ?? [];
                var resourceBlocked = dayBlocked
                    .Where(b => b.Resources.Any(r => r.ResourceId == resource.Id || members.Contains(r.ResourceId))).ToList();
                var blockedIntervals = BlockedTimeQueries.Intervals(resourceBlocked, resource.Id, resource.Instances, members.Contains);
                // One entry per blocked instance; a blocked member is one instance of its set, shown without its name.
                foreach (var interval in blockedIntervals)
                {
                    var b = resourceBlocked.First(x => x.Id == interval.BlockedTimeId);
                    var count = interval.MemberId is null ? BlockedTimeConflicts.Blocked(b.Resources.First(r => r.ResourceId == resource.Id).Instances, resource.Instances) : 1;
                    var intervalEnd = interval.End == DateTime.MaxValue ? dayEnd : interval.End;
                    var start = Clip(interval.Start, from, to);
                    var end = Clip(intervalEnd, from, to);
                    if (start >= end)
                    {
                        continue;
                    }

                    entries.Add(new CalendarEntry(start, end, CalendarEntryKind.Blocked,
                        Reason: b.EventId is { } blockEvent ? eventNames.GetValueOrDefault(blockEvent, b.Reason) : b.Reason, Blocked: count,
                        Instances: resource.Instances,
                        EventName: b.EventId is { } eventId ? eventNames.GetValueOrDefault(eventId) : null,
                        EventId: b.EventId is { } e && viewableEvents.Contains(e) ? e : null,
                        BlockId: b.EventId is null && mayManageBlocks ? b.Id : null,
                        Key: KeyOf(b.EventId is { } k ? $"e{k}" : $"x{b.Id}"))
                    {
                        LabelStart = Clip(interval.Start, day, dayEnd), LabelEnd = Clip(intervalEnd, day, dayEnd),
                    });
                }

                var (rows, freeRow) = CalendarLayout.Rows(resource.Instances, entries.Where(e => e.Start < e.End));
                var canBook = mayBookSelf && BookingRules.HasAccess(resource, party);
                var slots = canBook ? CalendarLayout.Slots(from, to, resource.SlotMinutes) : [];
                // Bookings around the day count too: their buffers may reach into it.
                var booked = bookings
                    .Where(b => b.ResourceId == resource.Id && b.Start < dayEnd.AddMinutes(Resource.MaxBufferMinutes)
                                && day.AddMinutes(-Resource.MaxBufferMinutes) < b.End)
                    .Select(b => new BookedInterval(b.Start, b.End))
                    .ToList();
                booked.AddRange(blockedIntervals);
                var latestStart = party.LatestStart(resource, now);
                var freeSlots = slots
                    .Select(s => CalendarLayout.IsFree(s, resource.SlotMinutes, resource.Instances, open[resource.Id], booked, now,
                        party.IgnoresBuffers ? 0 : resource.BufferBeforeMinutes, party.IgnoresBuffers ? 0 : resource.BufferAfterMinutes))
                    .ToList();

                result.Add(new CalendarResource(resource.Id, resource.LocalName(), resource.GroupId, resource.Group?.LocalName(), resource.Instances,
                    resource.SlotMinutes, resource.EffectiveMinDurationMinutes, canBook,
                    rows.Select(r => (IReadOnlyList<CalendarEntry>)r).ToList(), freeRow,
                    from < to ? CalendarLayout.Closed(from, to, open[resource.Id]) : [], slots, freeSlots,
                    from < to ? CalendarLayout.Highlights(from, to, colored[resource.Id]) : [], latestStart));
            }

            return new CalendarDay(day, from, to, result);
        }
    }

    private static DateTime Clip(DateTime value, DateTime from, DateTime to) => value < from ? from : value > to ? to : value;

    private static string Name(Dictionary<string, string> names, string? userId) =>
        userId is not null && names.TryGetValue(userId, out var name) ? name : "";

    private static async Task<Dictionary<string, string>> NamesAsync(ApplicationDbContext db, IEnumerable<string?> ids, CancellationToken ct)
    {
        var list = ids.OfType<string>().Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName }).ToListAsync(ct);
        return users.ToDictionary(u => u.Id, u => UserSearch.FullName(u.FirstName, u.LastName) ?? u.UserName ?? u.Id);
    }
}
