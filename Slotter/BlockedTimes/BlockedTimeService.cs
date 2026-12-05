using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.BlockedTimes;

/// <summary>Values of a blocked time to save. <see cref="Instances"/> null = all; <see cref="End"/> null = until further notice.</summary>
public sealed record BlockedTimeInput(IReadOnlyList<int> ResourceIds, DateTime Start, DateTime? End, int? Instances, string? Reason);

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

/// <summary>A booking that conflicts with a blocked time; listed for the keep or cancel choice.</summary>
public sealed record BlockedTimeConflict(int BookingId, BookingPerson? User, IReadOnlyList<string> Resources, DateTime Start, DateTime End);

/// <summary>
/// Outcome of a save. Problems: nothing saved. Conflicts without problems: nothing saved, the caller asks keep or cancel per booking
/// and saves again with the choices. Otherwise <see cref="Id"/> is the saved blocked time.
/// </summary>
public sealed record BlockedTimeResult(IReadOnlyList<BlockedTimeProblem> Problems, IReadOnlyList<BlockedTimeConflict> Conflicts, int? Id = null)
{
    public bool Succeeded => Problems.Count == 0 && Conflicts.Count == 0;

    public static BlockedTimeResult Fail(BlockedTimeProblemCode code, string field = BlockedTimeFields.General) =>
        new([new BlockedTimeProblem(code, field)], []);
}

public enum BlockedTimePeriod
{
    CurrentAndUpcoming,
    Past,
    All,
}

public sealed record BlockedTimeFilter(int? ResourceId = null, int? GroupId = null, BlockedTimePeriod Period = BlockedTimePeriod.CurrentAndUpcoming);

/// <summary>A blocked time with resource names and creator for list and form.</summary>
public sealed record BlockedTimeSummary(
    int Id,
    IReadOnlyList<int> ResourceIds,
    IReadOnlyList<string> Resources,
    DateTime Start,
    DateTime? End,
    int? Instances,
    string Reason,
    BookingPerson? CreatedBy,
    DateTime ChangedAt,
    bool IsRunning);

/// <summary>
/// Manages blocked times. Every method requires "manage blocked times" or the administrator role. Writes run under the SQLite write
/// lock (<c>BEGIN IMMEDIATE</c>), so the conflict list and the save see the same bookings.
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
        return (await SummariesAsync(db, db.BlockedTimes.AsNoTracking().Where(b => b.Id == id), ct)).FirstOrDefault();
    }

    /// <summary>
    /// Creates (<paramref name="id"/> null) or changes a blocked time. <paramref name="changedAt"/> is the version the form was opened
    /// with. <paramref name="cancel"/> holds the choice per listed booking (true = cancel); null on the first attempt. If the
    /// conflicting bookings differ from the keys of <paramref name="cancel"/>, nothing is saved and the result lists them.
    /// </summary>
    public async Task<BlockedTimeResult> SaveAsync(ClaimsPrincipal actor, int? id, DateTime? changedAt, BlockedTimeInput input,
        IReadOnlyDictionary<int, bool>? cancel, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        var problems = Validate(input);
        if (problems.Count > 0)
        {
            return new BlockedTimeResult(problems, []);
        }

        var actorId = UserId(actor);
        var reason = input.Reason!.Trim();
        var resourceIds = input.ResourceIds.Distinct().ToList();
        BlockedTime entity;
        Snapshot? before = null;
        List<Booking> cancelled;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var resources = await db.Resources.AsNoTracking().Where(r => resourceIds.Contains(r.Id)).ToListAsync(ct);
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

                if (loaded.ChangedAt != changedAt)
                {
                    return BlockedTimeResult.Fail(BlockedTimeProblemCode.ChangedMeanwhile);
                }

                entity = loaded;
                before = Snapshot.Of(loaded, loaded.Resources.Select(r => r.Resource!.Name));
            }
            else
            {
                entity = new BlockedTime { CreatedById = actorId, CreatedAt = clock.UtcNow };
            }

            var conflicts = await ConflictsAsync(db, id, resources, input.Start, input.End, input.Instances, ct);
            if (cancel is null ? conflicts.Count > 0 : !conflicts.Select(c => c.BookingId).ToHashSet().SetEquals(cancel.Keys))
            {
                return new BlockedTimeResult([], conflicts);
            }

            entity.Start = input.Start;
            entity.End = input.End;
            entity.Instances = input.Instances;
            entity.Reason = reason;
            entity.ChangedAt = clock.UtcNow;
            entity.Resources.RemoveAll(r => !resourceIds.Contains(r.ResourceId));
            entity.Resources.AddRange(resourceIds.Where(r => entity.Resources.All(e => e.ResourceId != r))
                .Select(r => new BlockedTimeResource { ResourceId = r }));
            if (id is null)
            {
                db.BlockedTimes.Add(entity);
            }

            var toCancel = cancel?.Where(c => c.Value).Select(c => c.Key).ToList() ?? [];
            cancelled = await bookings.CancelForBlockedTimeAsync(db, toCancel, actorId, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var after = new Snapshot(Names(resourceIds, await ResourceNamesAsync(resourceIds, ct)), entity.Start, entity.End,
            entity.Instances, entity.Reason);
        if (before is null)
        {
            await RecordAsync(actor, EventTypes.Resources.BlockedTimeCreated, entity.Id, after, null, ct);
        }
        else if (Snapshot.Changes(before, after) is { Count: > 0 } changes)
        {
            await RecordAsync(actor, EventTypes.Resources.BlockedTimeChanged, entity.Id, after, changes, ct);
        }

        await bookings.NotifyBlockedTimeCancellationsAsync(actor, cancelled, new BlockedTimeCause(entity.Start, entity.End, entity.Reason), ct);
        return new BlockedTimeResult([], [], entity.Id);
    }

    /// <summary>Sets the end of a running blocked time to now. Ending never adds conflicts, so no booking is checked.</summary>
    public async Task<BlockedTimeResult> EndNowAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        var now = clock.Now;
        BlockedTime entity;
        Snapshot before;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(b => b.Id == id, ct);
            if (loaded is null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotFound);
            }

            if (loaded.Start > now || loaded.End <= now)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotRunning);
            }

            entity = loaded;
            before = Snapshot.Of(loaded, loaded.Resources.Select(r => r.Resource!.Name));
            entity.End = now;
            entity.ChangedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var after = before with { End = now };
        await RecordAsync(actor, EventTypes.Resources.BlockedTimeChanged, id, after, Snapshot.Changes(before, after), ct);
        return new BlockedTimeResult([], [], id);
    }

    public async Task<BlockedTimeResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotAllowed);
        }

        Snapshot snapshot;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var loaded = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(b => b.Id == id, ct);
            if (loaded is null)
            {
                return BlockedTimeResult.Fail(BlockedTimeProblemCode.NotFound);
            }

            snapshot = Snapshot.Of(loaded, loaded.Resources.Select(r => r.Resource!.Name));
            db.BlockedTimes.Remove(loaded);
            await db.SaveChangesAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Resources.BlockedTimeDeleted, id, snapshot, null, ct);
        return new BlockedTimeResult([], [], id);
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

        if (input.Instances is < 1 or > BlockedTime.MaxInstances)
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

    /// <summary>Bookings that have not ended, are not cancelled and exceed the instances together with the blocked time.</summary>
    private async Task<List<BlockedTimeConflict>> ConflictsAsync(ApplicationDbContext db, int? id, List<Resource> resources,
        DateTime start, DateTime? end, int? instances, CancellationToken ct)
    {
        var now = clock.Now;
        var until = end ?? DateTime.MaxValue;
        var ids = new HashSet<int>();
        foreach (var resource in resources)
        {
            var blocked = BlockedTimeQueries.Intervals(
                await BlockedTimeQueries.OverlappingAsync(db, resource.Id, start, until, excludeId: id, ct), resource.Instances);
            blocked.AddRange(BlockedTimeConflicts.Intervals(id ?? 0, start, end, instances, resource.Instances));
            var resourceId = resource.Id;
            var booked = await db.BookingItems
                .Where(i => i.ResourceId == resourceId)
                .Join(db.Bookings, i => i.BookingId, b => b.Id, (_, b) => b)
                .Where(b => b.CancelledAt == null && b.End > now && b.Start < until && start < b.End)
                .Select(b => new BookingSpan(b.Id, b.Start, b.End))
                .ToListAsync(ct);
            ids.UnionWith(BlockedTimeConflicts.Find(resource.Instances, start, end, blocked, booked));
        }

        if (ids.Count == 0)
        {
            return [];
        }

        var list = await db.Bookings.AsNoTracking().Include(b => b.Items).Where(b => ids.Contains(b.Id))
            .OrderBy(b => b.Start).ThenBy(b => b.Id).ToListAsync(ct);
        var people = await PeopleAsync(db, list.Select(b => b.UserId), ct);
        return list.Select(b => new BlockedTimeConflict(b.Id, people.GetValueOrDefault(b.UserId ?? ""),
            b.Items.OrderBy(i => i.Id).Select(i => i.ResourceName).ToList(), b.Start, b.End)).ToList();
    }

    private async Task<List<BlockedTimeSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<BlockedTime> query, CancellationToken ct)
    {
        var list = await query.Include(b => b.Resources).ThenInclude(r => r.Resource).ToListAsync(ct);
        var people = await PeopleAsync(db, list.Select(b => b.CreatedById), ct);
        var now = clock.Now;
        return list.Select(b =>
        {
            var resources = b.Resources.Select(r => r.Resource!).OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            return new BlockedTimeSummary(b.Id, resources.Select(r => r.Id).ToList(), resources.Select(r => r.Name).ToList(), b.Start, b.End,
                b.Instances, b.Reason, people.GetValueOrDefault(b.CreatedById ?? ""), b.ChangedAt, b.Start <= now && (b.End is null || now < b.End));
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

    private async Task<Dictionary<int, string>> ResourceNamesAsync(List<int> ids, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Resources.AsNoTracking().Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, ct);
    }

    private static List<string> Names(List<int> ids, Dictionary<int, string> names) =>
        ids.Select(i => names.GetValueOrDefault(i, "")).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();

    private async Task<bool> MayManageAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissions.HasPermissionAsync(userId, Permissions.ManageBlockedTimes, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, int id, Snapshot snapshot, List<string>? changes, CancellationToken ct)
    {
        var details = new Dictionary<string, string>
        {
            [EventDetailKeys.Interval] = BlockedTimeFormat.InvariantPeriod(snapshot.Start, snapshot.End),
            [EventDetailKeys.BlockReason] = snapshot.Reason,
        };
        if (changes is not null)
        {
            details[EventDetailKeys.Changes] = string.Join("; ", changes);
        }

        return events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.BlockedTime, id.ToString(CultureInfo.InvariantCulture), string.Join(", ", snapshot.Resources)),
            details), ct);
    }

    private static string UserId(ClaimsPrincipal actor) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("The actor has no user id.");

    /// <summary>Field values for the change list of the event log; culture-independent.</summary>
    private sealed record Snapshot(IReadOnlyList<string> Resources, DateTime Start, DateTime? End, int? Instances, string Reason)
    {
        public static Snapshot Of(BlockedTime b, IEnumerable<string> resources) =>
            new(resources.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList(), b.Start, b.End, b.Instances, b.Reason);

        /// <summary>"Field: old → new" for each changed field; field names are the <see cref="BlockedTimeFields"/> codes.</summary>
        public static List<string> Changes(Snapshot before, Snapshot after)
        {
            var changes = new List<string>();
            void Add(string field, string old, string @new)
            {
                if (old != @new)
                {
                    changes.Add($"{field}: {old} → {@new}");
                }
            }

            Add("Resources", string.Join(", ", before.Resources), string.Join(", ", after.Resources));
            Add("Start", Time(before.Start), Time(after.Start));
            Add("End", before.End is { } be ? Time(be) : "–", after.End is { } ae ? Time(ae) : "–");
            Add("Instances", Count(before.Instances), Count(after.Instances));
            Add("Reason", before.Reason, after.Reason);
            return changes;

            static string Count(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "all";
        }

        private static string Time(DateTime t) => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
