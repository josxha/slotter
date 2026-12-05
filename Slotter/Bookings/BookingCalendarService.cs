using System.Security.Claims;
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
    LocalClock clock)
{
    private sealed record BookingRow(int ResourceId, int BookingId, DateTime Start, DateTime End, string? UserId);

    /// <summary>Resource groups that have resources, by name.</summary>
    public async Task<List<NamedItem<int>>> GetGroupsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var groups = await db.ResourceGroups.AsNoTracking()
            .Where(g => db.Resources.Any(r => r.GroupId == g.Id))
            .Select(g => new NamedItem<int>(g.Id, g.Name))
            .ToListAsync(ct);
        return groups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// The calendar of <paramref name="date"/> for <paramref name="actor"/>, limited to the resources of <paramref name="groupIds"/>
    /// (all resources if empty), sorted by group (no group last), then name. Bookings of other users carry the booking id and the
    /// user name only if the actor holds "view bookings" or is an administrator.
    /// </summary>
    public async Task<CalendarDay> GetDayAsync(ClaimsPrincipal actor, DateTime date, IReadOnlyCollection<int> groupIds,
        CancellationToken ct = default)
    {
        var day = date.Date;
        var dayEnd = day.AddDays(1);
        var userId = actor.UserId();
        var party = await resources.GetPartyAsync(userId, ct);
        var mayViewAll = party.IsAdministrator || await permissions.HasPermissionAsync(userId, Permissions.ViewBookings, ct);
        var mayBookSelf = party.IsAdministrator || party.MayBookSelf;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Resources.AsNoTracking()
            .Include(r => r.Roles).Include(r => r.RoleSchedules).Include(r => r.Group)
            .Where(r => groupIds.Count == 0 || (r.GroupId != null && groupIds.Contains(r.GroupId.Value)))
            .AsSplitQuery()
            .ToListAsync(ct);
        list = list
            .OrderBy(r => r.Group is null)
            .ThenBy(r => r.Group?.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var ids = list.Select(r => r.Id).ToList();

        var bookings = await db.BookingItems.AsNoTracking()
            .Where(i => ids.Contains(i.ResourceId))
            .Join(db.Bookings, i => i.BookingId, b => b.Id, (i, b) => new { i.ResourceId, Booking = b })
            .Where(x => x.Booking.CancelledAt == null && x.Booking.Start < dayEnd && day < x.Booking.End)
            .Select(x => new BookingRow(x.ResourceId, x.Booking.Id, x.Booking.Start, x.Booking.End, x.Booking.UserId))
            .ToListAsync(ct);
        var blocked = await db.BlockedTimes.AsNoTracking()
            .Include(b => b.Resources)
            .Where(b => b.Resources.Any(r => ids.Contains(r.ResourceId)) && b.Start < dayEnd && (b.End == null || day < b.End))
            .ToListAsync(ct);
        var names = mayViewAll ? await NamesAsync(db, bookings.Select(b => b.UserId), ct) : [];

        // Opening hours that apply to the viewer, per resource (union of the applicable schedules).
        var schedules = new Dictionary<int, OpeningHoursSchedule?>();
        var open = new Dictionary<int, List<TimeWindow>>();
        foreach (var resource in list)
        {
            var windows = new List<TimeWindow>();
            foreach (var scheduleId in BookingRules.ApplicableScheduleIds(resource, party))
            {
                if (!schedules.TryGetValue(scheduleId, out var schedule))
                {
                    schedules[scheduleId] = schedule = await openingHours.GetAsync(scheduleId, ct);
                }

                if (schedule is not null)
                {
                    windows.AddRange(OpeningHoursCalculator.GetDay(schedule, DateOnly.FromDateTime(day)).Windows);
                }
            }

            open[resource.Id] = TimeWindow.Normalize(windows);
        }

        var (from, to) = CalendarLayout.Range(day, open.Values.SelectMany(w => w), bookings.Select(b => (b.Start, b.End)));
        var now = clock.Now;
        var result = new List<CalendarResource>();
        foreach (var resource in list)
        {
            var entries = new List<CalendarEntry>();
            foreach (var b in bookings.Where(b => b.ResourceId == resource.Id))
            {
                var own = b.UserId == userId;
                entries.Add(new CalendarEntry(Clip(b.Start, from, to), Clip(b.End, from, to),
                    own ? CalendarEntryKind.OwnBooking : CalendarEntryKind.Booking,
                    BookingId: own || mayViewAll ? b.BookingId : null,
                    UserName: mayViewAll && !own ? Name(names, b.UserId) : null));
            }

            var resourceBlocked = blocked.Where(b => b.Resources.Any(r => r.ResourceId == resource.Id)).ToList();
            foreach (var b in resourceBlocked)
            {
                var count = BlockedTimeConflicts.Blocked(b.Instances, resource.Instances);
                var start = Clip(b.Start, from, to);
                var end = Clip(b.End ?? dayEnd, from, to);
                if (start >= end)
                {
                    continue;
                }

                for (var i = 0; i < count; i++)
                {
                    entries.Add(new CalendarEntry(start, end, CalendarEntryKind.Blocked, Reason: b.Reason, Blocked: count,
                        Instances: resource.Instances));
                }
            }

            var (rows, freeCount) = CalendarLayout.Rows(resource.Instances, entries.Where(e => e.Start < e.End));
            var canBook = mayBookSelf && BookingRules.HasAccess(resource, party);
            var slots = canBook ? CalendarLayout.Slots(from, to, resource.SlotMinutes) : [];
            var booked = bookings.Where(b => b.ResourceId == resource.Id).Select(b => new BookedInterval(b.Start, b.End)).ToList();
            booked.AddRange(BlockedTimeQueries.Intervals(resourceBlocked, resource.Instances));
            var freeSlots = slots
                .Select(s => CalendarLayout.IsFree(s, resource.SlotMinutes, resource.Instances, open[resource.Id], booked, now))
                .ToList();

            result.Add(new CalendarResource(resource.Id, resource.Name, resource.GroupId, resource.Group?.Name, resource.Instances,
                resource.SlotMinutes, resource.EffectiveMinDurationMinutes, canBook,
                rows.Select(r => (IReadOnlyList<CalendarEntry>)r).ToList(), freeCount,
                from < to ? CalendarLayout.Closed(from, to, open[resource.Id]) : [], slots, freeSlots));
        }

        return new CalendarDay(day, from, to, result);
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
