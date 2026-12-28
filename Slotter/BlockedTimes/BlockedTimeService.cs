using Slotter.Localization;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.BlockedTimes;

/// <summary>
/// Values of a blocked time to save. <see cref="Instances"/> is the number blocked of each resource (null = all) unless
/// <see cref="InstancesOf"/> gives one for it; <see cref="End"/> null = until further notice.
/// </summary>
public sealed record BlockedTimeInput(IReadOnlyList<int> ResourceIds, DateTime Start, DateTime? End, int? Instances, string? Reason,
    IReadOnlyDictionary<int, int?>? InstancesOf = null)
{
    /// <summary>Blocked instances of <paramref name="resourceId"/>; null = all.</summary>
    public int? For(int resourceId) => InstancesOf is not null && InstancesOf.TryGetValue(resourceId, out var n) ? n : Instances;
}

/// <summary>Reason a blocked time is rejected. UI text from resx <c>BlockedTime_Problem_{name}</c>.</summary>
public enum BlockedTimeProblemCode
{
    NotAllowed,
    NotFound,
    ChangedMeanwhile,
    NoResource,
    ResourceNotFound,
    EndBeforeStart,
    ReasonRequired,
    ReasonTooLong,
    InstancesOutOfRange,
    NotRunning,

    /// <summary>The blocked time belongs to an event and is changed only through it.</summary>
    BelongsToEvent,

    /// <summary>The booking to cancel is cancelled, has ended or no longer conflicts with the blocked time.</summary>
    NoLongerConflicting,
}

public static class BlockedTimeFields
{
    public const string General = "";
    public const string Resources = "Resources";
    public const string End = "End";
    public const string Instances = "Instances";
    public const string Reason = "Reason";
}

public sealed record BlockedTimeProblem(BlockedTimeProblemCode Code, string Field = BlockedTimeFields.General);

/// <summary>A booking that conflicts with a blocked time or an event.</summary>
public sealed record BlockedTimeConflict(int BookingId, BookingPerson? User, string Resource, DateTime Start, DateTime End);

/// <summary>
/// Outcome of an operation on a blocked time. Problems: nothing changed. Otherwise <see cref="Id"/> is the blocked time and, after a
/// save, <see cref="ConflictCount"/> the number of bookings that conflict with it.
/// </summary>
public sealed record BlockedTimeResult(IReadOnlyList<BlockedTimeProblem> Problems, int? Id = null, int ConflictCount = 0)
{
    public bool Succeeded => Problems.Count == 0;

    public static BlockedTimeResult Fail(BlockedTimeProblemCode code, string field = BlockedTimeFields.General) =>
        new([new BlockedTimeProblem(code, field)]);
}

public enum BlockedTimePeriod
{
    CurrentAndUpcoming,
    Past,
    All,
}

public sealed record BlockedTimeFilter(int? ResourceId = null, int? GroupId = null, BlockedTimePeriod Period = BlockedTimePeriod.CurrentAndUpcoming);

/// <summary>
/// A blocked time with resource names and creator for list and form. <see cref="Instances"/> are the blocked instances per resource
/// (null = all), <see cref="Totals"/> the instances of each resource, both in the order of <see cref="ResourceIds"/>.
/// </summary>
public sealed record BlockedTimeSummary(
    int Id,
    IReadOnlyList<int> ResourceIds,
    IReadOnlyList<string> Resources,
    DateTime Start,
    DateTime? End,
    IReadOnlyList<int?> Instances,
    IReadOnlyList<int> Totals,
    string Reason,
    BookingPerson? CreatedBy,
    DateTime ChangedAt,
    bool IsRunning,
    EventLink? Event = null);

/// <summary>
/// Manages blocked times ("blocks" in the UI and specs). Every method requires "Manage blocks" or the administrator role. Conflicting
/// bookings are computed when read, never stored; they do not prevent saving. Writes run under the database write lock
/// (<see cref="Slotter.Data.WriteLock"/>), so a cancellation checks the conflict against the bookings it changes.
/// </summary>
public sealed class BlockedTimeService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    BookingService bookings,
    LocalClock clock,
    IEventRecorder events)
{
    /// <summary>Blocked times matching <paramref name="filter"/>, by start descending; null without permission.</summary>
    public async Task<List<BlockedTimeSummary>?> GetAllAsync(ClaimsPrincipal actor, BlockedTimeFilter filter, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.Now;
        var query = db.BlockedTimes.AsNoTracking();
        query = filter.Period switch
        {
            BlockedTimePeriod.CurrentAndUpcoming => query.Where(b => b.End == null || b.End > now),
            BlockedTimePeriod.Past => query.Where(b => b.End != null && b.End <= now),
            _ => query,
        };
        if (filter.ResourceId is { } resourceId)
        {
            query = query.Where(b => b.Resources.Any(r => r.ResourceId == resourceId));
        }

        if (filter.GroupId is { } groupId)
        {
            query = query.Where(b => b.Resources.Any(r => r.Resource!.GroupId == groupId));
        }

        return await SummariesAsync(db, query.OrderByDescending(b => b.Start).ThenByDescending(b => b.Id), ct);
    }

    /// <summary>The blocked time, or null if it does not exist or the actor lacks permission.</summary>
    public async Task<BlockedTimeSummary?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await SummariesAsync(db, db.BlockedTimes.AsNoTracking().Where(b => b.Id == id && b.EventId == null), ct)).FirstOrDefault();
    }

    /// <summary>
    /// Creates (<paramref name="id"/> null) or changes a blocked time. <paramref name="changedAt"/> is the version the form was opened
    /// with. Conflicting bookings are kept; the result counts them.
    /// </summary>
    public async Task<BlockedTimeResult> SaveAsync(ClaimsPrincipal actor, int? id, DateTime? changedAt, BlockedTimeInput input,
        CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        var problems = Validate(input);
        if (problems.Count > 0)
        {
            return new BlockedTimeResult(problems);
        }

        var actorId = UserId(actor);
        var reason = input.Reason!.Trim();
        var resourceIds = input.ResourceIds.Distinct().ToList();
        BlockedTime entity;
        BlockedTimeSnapshot? before = null;
        List<Resource> resources;
        int conflicts;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Tracked: the rows below refer to them.
            resources = await db.Resources.Where(r => resourceIds.Contains(r.Id)).ToListAsync(ct);
            if (resources.Count != resourceIds.Count)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.ResourceNotFound, BlockedTimeFields.Resources);
            }

            if (id is { } existingId)
            {
                var loaded = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource)
                    .FirstOrDefaultAsync(b => b.Id == existingId, ct);
                if (loaded is null)
                {
                    return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotFound);
                }

                if (loaded.EventId is not null)
                {
                    return BlockedTimeResult.Fail(BlockedTimeProblemCode.BelongsToEvent);
                }

                if (loaded.ChangedAt != changedAt)
                {
                    return BlockedTimeResult.Fail(BlockedTimeProblemCode.ChangedMeanwhile);
                }

                entity = loaded;
                before = BlockedTimeSnapshot.Of(loaded);
            }
            else
            {
                entity = new BlockedTime { CreatedById = actorId, CreatedAt = clock.UtcNow };
            }

            entity.Start = input.Start;
            entity.End = input.End;
            entity.Reason = reason;
            entity.ChangedAt = clock.UtcNow;
            entity.Resources.RemoveAll(r => !resourceIds.Contains(r.ResourceId));
            entity.Resources.AddRange(resourceIds.Where(r => entity.Resources.All(e => e.ResourceId != r))
                .Select(r => new BlockedTimeResource { ResourceId = r }));
            foreach (var row in entity.Resources)
            {
                (row.Instances, row.Resource) = (input.For(row.ResourceId), resources.First(r => r.Id == row.ResourceId));
            }

            if (id is null)
            {
                db.BlockedTimes.Add(entity);
            }

            await db.SaveChangesAsync(ct);
            conflicts = (await ConflictIdsAsync(db, entity, ct)).Count;
            await tx.CommitAsync(ct);
        }

        var after = BlockedTimeSnapshot.Of(entity);
        if (before is null)
        {
            await RecordAsync(actor, EventTypes.Resources.BlockedTimeCreated, entity.Id, after, null, ct);
        }
        else if (BlockedTimeSnapshot.Changes(before, after) is { Count: > 0 } changes)
        {
            await RecordAsync(actor, EventTypes.Resources.BlockedTimeChanged, entity.Id, after, changes, ct);
        }

        return new BlockedTimeResult([], entity.Id, conflicts);
    }

    /// <summary>
    /// Bookings that conflict with the stored blocked time <paramref name="id"/>, by start: not cancelled, not ended and, with all
    /// blocked times and bookings, above the instances of a resource at some moment of the blocked time. Empty for blocked times of
    /// events (their conflicts are handled by the event); null if it does not exist or the actor lacks permission.
    /// </summary>
    public async Task<List<BlockedTimeConflict>?> GetConflictsAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stored = await db.BlockedTimes.AsNoTracking().Include(b => b.Resources).ThenInclude(r => r.Resource)
            .FirstOrDefaultAsync(b => b.Id == id, ct);
        if (stored is null)
        {
            return null;
        }

        return stored.EventId is null ? await DescribeAsync(db, await ConflictIdsAsync(db, stored, ct), ct) : [];
    }

    /// <summary>
    /// Cancels <paramref name="bookingId"/> because it conflicts with the blocked time <paramref name="id"/>, regardless of
    /// cancellation deadlines; the user gets the cancellation email with period and reason of the blocked time. Rejected with
    /// <see cref="BlockedTimeProblemCode.NoLongerConflicting"/> if the booking does not conflict with it (any more).
    /// </summary>
    public async Task<BlockedTimeResult> CancelConflictingAsync(ClaimsPrincipal actor, int id, int bookingId, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        BlockedTime stored;
        List<Booking> cancelled;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.BlockedTimes.AsNoTracking().Include(b => b.Resources).ThenInclude(r => r.Resource)
                .FirstOrDefaultAsync(b => b.Id == id, ct);
            if (loaded is null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotFound);
            }

            if (loaded.EventId is not null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.BelongsToEvent);
            }

            if (!(await ConflictIdsAsync(db, loaded, ct)).Contains(bookingId))
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NoLongerConflicting);
            }

            stored = loaded;
            cancelled = await bookings.CancelForBlockedTimeAsync(db, [bookingId], UserId(actor), ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await bookings.NotifyBlockedTimeCancellationsAsync(actor, cancelled, new BlockedTimeCause(stored.Start, stored.End, stored.Reason), ct);
        return new BlockedTimeResult([], id);
    }

    /// <summary>
    /// Sets the end of a running blocked time to now. Ending never adds conflicts, so no booking is checked. A blocked time that starts
    /// now or later is not running (its end would not be after its start).
    /// </summary>
    public async Task<BlockedTimeResult> EndNowAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        var now = clock.Now;
        BlockedTime entity;
        BlockedTimeSnapshot before;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(b => b.Id == id, ct);
            if (loaded is null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotFound);
            }

            if (loaded.EventId is not null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.BelongsToEvent);
            }

            if (loaded.Start >= now || loaded.End <= now)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotRunning);
            }

            entity = loaded;
            before = BlockedTimeSnapshot.Of(loaded);
            entity.End = now;
            entity.ChangedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var after = before with { End = now };
        await RecordAsync(actor, EventTypes.Resources.BlockedTimeChanged, id, after, BlockedTimeSnapshot.Changes(before, after), ct);
        return new BlockedTimeResult([], id);
    }

    public async Task<BlockedTimeResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        BlockedTimeSnapshot snapshot;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var loaded = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(b => b.Id == id, ct);
            if (loaded is null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotFound);
            }

            if (loaded.EventId is not null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.BelongsToEvent);
            }

            snapshot = BlockedTimeSnapshot.Of(loaded);
            db.BlockedTimes.Remove(loaded);
            await db.SaveChangesAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Resources.BlockedTimeDeleted, id, snapshot, null, ct);
        return new BlockedTimeResult([], id);
    }

    /// <summary>Field problems of <paramref name="input"/>; pure apart from the clock-free rules of <see cref="BlockedTime"/>.</summary>
    public static List<BlockedTimeProblem> Validate(BlockedTimeInput input)
    {
        var problems = new List<BlockedTimeProblem>();
        if (input.ResourceIds.Count == 0)
        {
            problems.Add(new(BlockedTimeProblemCode.NoResource, BlockedTimeFields.Resources));
        }

        if (input.End is { } end && end <= input.Start)
        {
            problems.Add(new(BlockedTimeProblemCode.EndBeforeStart, BlockedTimeFields.End));
        }

        if (input.ResourceIds.Append(-1).Select(input.For).Any(n => n is < 1 or > BlockedTime.MaxInstances))
        {
            problems.Add(new(BlockedTimeProblemCode.InstancesOutOfRange, BlockedTimeFields.Instances));
        }

        var reason = input.Reason?.Trim() ?? "";
        if (reason.Length == 0)
        {
            problems.Add(new(BlockedTimeProblemCode.ReasonRequired, BlockedTimeFields.Reason));
        }
        else if (reason.Length > BlockedTime.ReasonMaxLength)
        {
            problems.Add(new(BlockedTimeProblemCode.ReasonTooLong, BlockedTimeFields.Reason));
        }

        return problems;
    }

    /// <summary>
    /// Ids of the bookings that conflict with <paramref name="stored"/> (rows with resources loaded), over all its resources. A member
    /// counts on its set, once per set.
    /// </summary>
    private async Task<HashSet<int>> ConflictIdsAsync(ApplicationDbContext db, BlockedTime stored, CancellationToken ct)
    {
        var rows = stored.Resources.Select(r => (r.ResourceId, r.Instances)).ToList();
        var ids = new HashSet<int>();
        foreach (var resource in stored.Resources.Select(r => r.Resource!).DistinctBy(r => r.SetId ?? r.Id))
        {
            ids.UnionWith(await ConflictingAsync(db, stored.Id, null, resource, stored.Start, stored.End, rows, ct));
        }

        return ids;
    }

    /// <summary>The bookings <paramref name="ids"/> as conflicts, by start.</summary>
    internal static async Task<List<BlockedTimeConflict>> DescribeAsync(ApplicationDbContext db, IReadOnlyCollection<int> ids,
        CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var idList = ids.ToList();
        var list = await db.Bookings.AsNoTracking().Where(b => idList.Contains(b.Id))
            .OrderBy(b => b.Start).ThenBy(b => b.Id).ToListAsync(ct);
        var people = await PeopleAsync(db, list.Select(b => b.UserId), ct);
        return list.Select(b => new BlockedTimeConflict(b.Id, people.GetValueOrDefault(b.UserId ?? ""),
            BookingFormat.ResourceName(b), b.Start, b.End)).ToList();
    }

    /// <summary>
    /// Ids of bookings of <paramref name="resource"/> that exceed its instances in [<paramref name="start"/>, <paramref name="end"/>)
    /// together with all other blocked times and <paramref name="blocked"/> instances (null = all) of the blocked time <paramref name="id"/>.
    /// </summary>
    internal async Task<HashSet<int>> ConflictingAsync(ApplicationDbContext db, int? id, Resource resource, DateTime start, DateTime? end,
        int? blocked, CancellationToken ct) =>
        await ConflictingAsync(db, id, null, resource, start, end, blocked, ct);

    /// <summary>Like the overload with the rows of the blocked time: <paramref name="blocked"/> instances of <paramref name="resource"/> only.</summary>
    internal Task<HashSet<int>> ConflictingAsync(ApplicationDbContext db, int? id, int? eventId, Resource resource, DateTime start,
        DateTime? end, int? blocked, CancellationToken ct) =>
        ConflictingAsync(db, id, eventId, resource, start, end, [(resource.Id, blocked)], ct);

    /// <summary>
    /// Like <see cref="ConflictingAsync(ApplicationDbContext, int?, Resource, DateTime, DateTime?, int?, CancellationToken)"/>; bookings
    /// of events are never listed (they change only through their event) but occupy instances like blocked times, except those of
    /// <paramref name="eventId"/>.
    /// </summary>
    /// <remarks>
    /// For a member the bookings of its set are checked, with the member blocked once. <paramref name="rows"/> are the resources of
    /// the blocked time <paramref name="id"/> with their blocked instances, so that a set and its members in one blocked time count
    /// together.
    /// </remarks>
    internal async Task<HashSet<int>> ConflictingAsync(ApplicationDbContext db, int? id, int? eventId, Resource resource, DateTime start,
        DateTime? end, IReadOnlyCollection<(int ResourceId, int? Instances)> rows, CancellationToken ct)
    {
        var now = clock.Now;
        var until = end ?? DateTime.MaxValue;
        if (resource.SetId is { } setId)
        {
            resource = await db.Resources.AsNoTracking().FirstAsync(r => r.Id == setId, ct);
        }

        var resourceId = resource.Id;
        var memberIds = (await db.Resources.Where(r => r.SetId == resourceId).Select(r => r.Id).ToListAsync(ct)).ToHashSet();
        var pending = new BlockedTime
        {
            Id = id ?? 0, Start = start, End = end,
            Resources = rows.Where(r => r.ResourceId == resourceId || memberIds.Contains(r.ResourceId))
                .Select(r => new BlockedTimeResource { ResourceId = r.ResourceId, Instances = r.Instances }).ToList(),
        };
        var intervals = BlockedTimeQueries.Intervals(
            [.. await BlockedTimeQueries.OverlappingAsync(db, resourceId, start, until, excludeId: id, ct), pending],
            resourceId, resource.Instances, memberIds.Contains);
        var booked = await db.Bookings
            .Where(b => b.ResourceId == resourceId && b.CancelledAt == null && b.End > now && b.Start < until && start < b.End && (eventId == null || b.EventId != eventId))
            .Select(b => new { b.Id, b.Start, b.End, b.EventId })
            .ToListAsync(ct);
        intervals.AddRange(booked.Where(b => b.EventId is not null).Select(b => new BookedInterval(b.Start, b.End) { EventId = b.EventId }));
        return BlockedTimeConflicts.Find(resource.Instances, start, end, intervals,
            booked.Where(b => b.EventId is null).Select(b => new BookingSpan(b.Id, b.Start, b.End)).ToList()).ToHashSet();
    }

    private async Task<List<BlockedTimeSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<BlockedTime> query, CancellationToken ct)
    {
        var list = await query.Include(b => b.Resources).ThenInclude(r => r.Resource).ToListAsync(ct);
        var people = await PeopleAsync(db, list.Select(b => b.CreatedById), ct);
        var eventIds = list.Select(b => b.EventId).OfType<int>().Distinct().ToList();
        var links = eventIds.Count == 0
            ? []
            : await db.Events.AsNoTracking().Where(e => eventIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => new EventLink(e.Id, e.LocalName()), ct);
        var now = clock.Now;
        return list.Select(b =>
        {
            var rows = b.Resources.OrderBy(r => r.Resource!.LocalName(), StringComparer.CurrentCultureIgnoreCase).ToList();
            return new BlockedTimeSummary(b.Id, rows.Select(r => r.ResourceId).ToList(), rows.Select(r => r.Resource!.LocalName()).ToList(), b.Start, b.End,
                rows.Select(r => r.Instances).ToList(), rows.Select(r => r.Resource!.Instances).ToList(), b.Reason, people.GetValueOrDefault(b.CreatedById ?? ""), b.ChangedAt, b.Start <= now && (b.End is null || now < b.End),
                links.GetValueOrDefault(b.EventId ?? 0));
        }).ToList();
    }

    private static async Task<Dictionary<string, BookingPerson>> PeopleAsync(ApplicationDbContext db, IEnumerable<string?> ids,
        CancellationToken ct)
    {
        var list = ids.OfType<string>().Distinct().ToList();
        return await db.Users.AsNoTracking()
            .Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), ct);
    }

    private async Task<bool> MayManageAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissions.HasPermissionAsync(userId, Permissions.ManageBlockedTimes, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, int id, BlockedTimeSnapshot snapshot, List<string>? changes,
        CancellationToken ct) =>
        BlockedTimeEvents.RecordAsync(events, actor, type, id, snapshot, changes, ct);

    private static string UserId(ClaimsPrincipal actor) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("The actor has no user id.");
}
