using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Events;

/// <summary>A resource of an event to save. <see cref="Instances"/> null = all.</summary>
public sealed record EventResourceInput(int ResourceId, EventResourceMode Mode, int? Instances);

/// <summary>Values of an event to save. <see cref="Fee"/> null = free.</summary>
public sealed record EventInput(
    string? Name,
    string? Description,
    DateTime Start,
    DateTime End,
    int? Places,
    decimal? Fee,
    string? ResponsibleUserId,
    IReadOnlyList<EventResourceInput> Resources);

/// <summary>Reason an event operation is rejected. UI text from resx <c>Event_Problem_{name}</c>.</summary>
public enum EventProblemCode
{
    NotAllowed,
    NotFound,
    ChangedMeanwhile,
    Ended,
    Cancelled,
    NameRequired,
    NameTooLong,
    DescriptionTooLong,
    EndBeforeStart,
    PlacesOutOfRange,
    FeeInvalid,
    ResponsibleRequired,
    ResponsibleNotFound,
    ResourceNotFound,
    ResourceTwice,
    InstancesOutOfRange,

    /// <summary>The start lies in the past and is new or changed.</summary>
    StartInPast,

    /// <summary>A used or blocked resource is not available; <see cref="EventProblem.Detail"/> says why.</summary>
    Resource,
    ReasonRequired,
    ReasonTooLong,

    /// <summary>A scheduled event that has not ended must be cancelled before it is deleted.</summary>
    CancelFirst,
}

public static class EventFields
{
    public const string General = "";
    public const string Name = "Name";
    public const string Description = "Description";
    public const string Start = "Start";
    public const string End = "End";
    public const string Places = "Places";
    public const string Fee = "Fee";
    public const string Responsible = "Responsible";
    public const string Resources = "Resources";
    public const string Reason = "Reason";
}

/// <param name="Resource">The resource for <see cref="EventProblemCode.InstancesOutOfRange"/>.</param>
/// <param name="Detail">For <see cref="EventProblemCode.Resource"/>: a booking problem naming the resource and the cause.</param>
public sealed record EventProblem(EventProblemCode Code, string Field = EventFields.General, string? Resource = null, BookingProblem? Detail = null);

/// <summary>
/// Outcome of an operation. Problems: nothing saved. Conflicts without problems: nothing saved, the caller asks keep or cancel per
/// booking and saves again with the choices. Otherwise <see cref="Id"/> is the event.
/// </summary>
public sealed record EventResult(IReadOnlyList<EventProblem> Problems, IReadOnlyList<BlockedTimeConflict> Conflicts, int? Id = null)
{
    public bool Succeeded => Problems.Count == 0 && Conflicts.Count == 0;

    public static EventResult Fail(EventProblemCode code, string field = EventFields.General) => new([new EventProblem(code, field)], []);
}

public enum EventPeriod
{
    CurrentAndUpcoming,
    Past,
    All,
}

public sealed record EventListFilter(EventPeriod Period = EventPeriod.CurrentAndUpcoming, bool ShowCancelled = false);

/// <param name="ResourceInstances">Instances of the resource.</param>
public sealed record EventResourceSummary(int ResourceId, string Name, EventResourceMode Mode, int? Instances, int ResourceInstances);

/// <summary>An event with names for list and form.</summary>
public sealed record EventSummary(
    int Id,
    string Name,
    string? Description,
    DateTime Start,
    DateTime End,
    int? Places,
    decimal? Fee,
    BookingPerson? Responsible,
    IReadOnlyList<EventResourceSummary> Resources,
    EventStatus Status,
    string? CancellationReason,
    BookingPerson? CreatedBy,
    DateTime ChangedAt,
    bool IsRunning,
    bool HasEnded)
{
    /// <summary>Scheduled and not ended: may be changed and cancelled.</summary>
    public bool IsChangeable => Status == EventStatus.Scheduled && !HasEnded;
}

/// <param name="Actor">Null after that account was deleted.</param>
public sealed record EventHistoryEntry(int Id, DateTime At, BookingPerson? Actor, EventChangeKind Kind, IReadOnlyList<EventFieldChange> Fields);

/// <summary>
/// Manages events. Every method requires "manage events" or the administrator role. Used resources become bookings of the
/// responsible user, blocked resources blocked times (see <see cref="BookingService.SyncEventBookingsAsync"/>). Writes run under the
/// SQLite write lock (<c>BEGIN IMMEDIATE</c>), so availability, conflicts and the save see the same data.
/// </summary>
public sealed class EventService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    ResourceService resources,
    BookingService bookings,
    BlockedTimeService blockedTimes,
    EventEmailSender emails,
    LocalClock clock,
    IEventRecorder events)
{
    /// <summary>Violations of the booking rules that apply to used resources; slots, minimum duration and options do not.</summary>
    private static readonly HashSet<BookingViolation> UseViolations =
        [BookingViolation.NoAccess, BookingViolation.SelfBookingNotAllowed, BookingViolation.OutsideOpeningHours, BookingViolation.UserNotFound];

    /// <summary>
    /// Events matching <paramref name="filter"/>; current and upcoming by start ascending, otherwise by start descending.
    /// Null without permission.
    /// </summary>
    public async Task<List<EventSummary>?> GetAllAsync(ClaimsPrincipal actor, EventListFilter filter, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.Now;
        var query = db.Events.AsNoTracking();
        if (!filter.ShowCancelled)
        {
            query = query.Where(e => e.Status == EventStatus.Scheduled);
        }

        query = filter.Period switch
        {
            EventPeriod.CurrentAndUpcoming => query.Where(e => e.End > now).OrderBy(e => e.Start).ThenBy(e => e.Id),
            EventPeriod.Past => query.Where(e => e.End <= now).OrderByDescending(e => e.Start).ThenByDescending(e => e.Id),
            _ => query.OrderByDescending(e => e.Start).ThenByDescending(e => e.Id),
        };
        return await SummariesAsync(db, query, ct);
    }

    /// <summary>The event, or null if it does not exist or the actor lacks permission.</summary>
    public async Task<EventSummary?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await SummariesAsync(db, db.Events.AsNoTracking().Where(e => e.Id == id), ct)).FirstOrDefault();
    }

    /// <summary>
    /// Creates (<paramref name="id"/> null) or changes an event. <paramref name="changedAt"/> is the version the form was opened with.
    /// <paramref name="cancel"/> holds the choice per listed booking (true = cancel); null on the first attempt. If the conflicting
    /// bookings differ from the keys of <paramref name="cancel"/>, nothing is saved and the result lists them.
    /// </summary>
    public async Task<EventResult> SaveAsync(ClaimsPrincipal actor, int? id, DateTime? changedAt, EventInput input,
        IReadOnlyDictionary<int, bool>? cancel, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return EventResult.Fail(EventProblemCode.NotAllowed);
        }

        var problems = Validate(input);
        if (problems.Count > 0)
        {
            return new EventResult(problems, []);
        }

        var actorId = UserId(actor);
        var responsibleId = input.ResponsibleUserId!;
        var resourceIds = input.Resources.Select(r => r.ResourceId).ToList();

        // Booking rules need their own context; they read configuration, not the rows this save writes.
        var ruleIssues = new List<(int ResourceId, BookingIssue Issue)>();
        foreach (var used in input.Resources.Where(r => r.Mode == EventResourceMode.Use))
        {
            var issues = await resources.CheckBookingAsync(responsibleId, responsibleId, used.ResourceId, input.Start, input.End, [], ct);
            if (issues is null)
            {
                return EventResult.Fail(EventProblemCode.ResourceNotFound, EventFields.Resources);
            }

            ruleIssues.AddRange(issues.Where(i => UseViolations.Contains(i.Violation)).Select(i => (used.ResourceId, i)));
        }

        Event entity;
        EventSnapshot? before = null;
        Dictionary<string, List<string>>? historyBefore = null;
        string? previousResponsible = null;
        List<Booking> cancelled;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var resourceList = await db.Resources.Where(r => resourceIds.Contains(r.Id)).ToListAsync(ct);
            if (resourceList.Count != resourceIds.Count)
            {
                return EventResult.Fail(EventProblemCode.ResourceNotFound, EventFields.Resources);
            }

            var byId = resourceList.ToDictionary(r => r.Id);
            problems.AddRange(ruleIssues.Where(x => x.Issue.Violation != BookingViolation.UserNotFound).Select(x =>
                new EventProblem(EventProblemCode.Resource, EventFields.Resources, byId[x.ResourceId].Name,
                    new BookingProblem(BookingProblemCode.ResourceRule, byId[x.ResourceId].Name, x.Issue))));
            foreach (var r in input.Resources.Where(r => r.Instances > byId[r.ResourceId].Instances))
            {
                problems.Add(new EventProblem(EventProblemCode.InstancesOutOfRange, EventFields.Resources, byId[r.ResourceId].Name));
            }

            if (!await db.Users.AnyAsync(u => u.Id == responsibleId && !u.IsDeactivated, ct))
            {
                problems.RemoveAll(p => p.Code == EventProblemCode.Resource);
                problems.Add(new EventProblem(EventProblemCode.ResponsibleNotFound, EventFields.Responsible));
            }

            if (id is { } existingId)
            {
                var loaded = await db.Events.Include(e => e.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(e => e.Id == existingId, ct);
                if (loaded is null)
                {
                    return EventResult.Fail(EventProblemCode.NotFound);
                }

                if (loaded.Status == EventStatus.Cancelled)
                {
                    return EventResult.Fail(EventProblemCode.Cancelled);
                }

                if (loaded.End <= clock.Now)
                {
                    return EventResult.Fail(EventProblemCode.Ended);
                }

                if (loaded.ChangedAt != changedAt)
                {
                    return EventResult.Fail(EventProblemCode.ChangedMeanwhile);
                }

                entity = loaded;
                previousResponsible = loaded.ResponsibleUserId;
                var previousName = await UserNameAsync(db, loaded.ResponsibleUserId, ct);
                before = EventSnapshot.Of(loaded, responsible: previousName);
                historyBefore = EventHistory.Snapshot(loaded, previousName);
            }
            else
            {
                entity = new Event { CreatedById = actorId, CreatedAt = clock.UtcNow, Status = EventStatus.Scheduled };
            }

            // Like bookings: a past start only stays if it is unchanged, so no usage is created in the past.
            if (input.Start < clock.Now && (id is null || input.Start != entity.Start))
            {
                problems.Add(new EventProblem(EventProblemCode.StartInPast, EventFields.Start));
            }

            if (problems.Count > 0)
            {
                return new EventResult(problems, []);
            }

            var ownBlockedTimes = id is null
                ? []
                : await db.BlockedTimes.Include(b => b.Resources).Where(b => b.EventId == id).ToListAsync(ct);
            problems.AddRange(await UnavailableAsync(db, id, input, byId, ct));
            if (problems.Count > 0)
            {
                return new EventResult(problems, []);
            }

            var conflicts = await ConflictsAsync(db, id is null ? null : entity, ownBlockedTimes, input, byId, ct);
            if (cancel is null ? conflicts.Count > 0 : !conflicts.Select(c => c.BookingId).ToHashSet().SetEquals(cancel.Keys))
            {
                return new EventResult([], conflicts);
            }

            entity.Name = input.Name!.Trim();
            entity.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
            entity.Start = input.Start;
            entity.End = input.End;
            entity.Places = input.Places;
            entity.Fee = input.Fee;
            entity.ResponsibleUserId = responsibleId;
            entity.ChangedAt = clock.UtcNow;
            entity.Resources.RemoveAll(r => !resourceIds.Contains(r.ResourceId));
            foreach (var r in input.Resources)
            {
                var row = entity.Resources.FirstOrDefault(e => e.ResourceId == r.ResourceId);
                if (row is null)
                {
                    row = new EventResource { ResourceId = r.ResourceId };
                    entity.Resources.Add(row);
                }

                (row.Mode, row.Instances, row.Resource) = (r.Mode, r.Instances, byId[r.ResourceId]);
            }

            if (id is null)
            {
                db.Events.Add(entity);
            }

            // The event needs its id before its blocked times and bookings refer to it.
            await db.SaveChangesAsync(ct);
            SyncBlockedTimes(db, entity, ownBlockedTimes, actorId);
            var toCancel = cancel?.Where(c => c.Value).Select(c => c.Key).ToList() ?? [];
            cancelled = await bookings.CancelForBlockedTimeAsync(db, toCancel, actorId, ct);
            await bookings.SyncEventBookingsAsync(db, entity.Id, responsibleId, actorId, entity.Start, entity.End, UsedCounts(entity), ct);
            var historyAfter = EventHistory.Snapshot(entity, await UserNameAsync(db, responsibleId, ct));
            if (historyBefore is null)
            {
                db.EventChanges.Add(HistoryEntry(entity.Id, actorId, EventChangeKind.Created, []));
            }
            else if (EventHistory.Compare(historyBefore, historyAfter) is { Count: > 0 } fields)
            {
                db.EventChanges.Add(HistoryEntry(entity.Id, actorId, EventChangeKind.Changed, fields));
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var after = EventSnapshot.Of(entity, responsible: await UserNameAsync(db, responsibleId, ct));
            if (before is null)
            {
                await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventCreated, entity.Id, after, null, ct);
            }
            else if (EventSnapshot.Changes(before, after) is { Count: > 0 } changes)
            {
                await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventChanged, entity.Id, after, changes, ct);
            }
        }

        await bookings.NotifyBlockedTimeCancellationsAsync(actor, cancelled, new BlockedTimeCause(entity.Start, entity.End, entity.Name), ct);
        if (responsibleId != actorId && responsibleId != previousResponsible)
        {
            await emails.SendAsync(Email.EmailTypes.EventAssigned, entity, responsibleId, actorId, ct);
        }

        return new EventResult([], [], entity.Id);
    }

    /// <summary>
    /// Cancels a scheduled event that has not ended: cancels its bookings and removes its blocked times. <paramref name="changedAt"/> is
    /// the version the dialog was opened with.
    /// </summary>
    public async Task<EventResult> CancelAsync(ClaimsPrincipal actor, int id, DateTime changedAt, string? reason, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return EventResult.Fail(EventProblemCode.NotAllowed);
        }

        var text = reason?.Trim() ?? "";
        if (text.Length == 0)
        {
            return EventResult.Fail(EventProblemCode.ReasonRequired, EventFields.Reason);
        }

        if (text.Length > Event.CancellationReasonMaxLength)
        {
            return EventResult.Fail(EventProblemCode.ReasonTooLong, EventFields.Reason);
        }

        var actorId = UserId(actor);
        Event entity;
        EventSnapshot snapshot;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Events.Include(e => e.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(e => e.Id == id, ct);
            if (loaded is null)
            {
                return EventResult.Fail(EventProblemCode.NotFound);
            }

            if (loaded.Status == EventStatus.Cancelled)
            {
                return EventResult.Fail(EventProblemCode.Cancelled);
            }

            if (loaded.End <= clock.Now)
            {
                return EventResult.Fail(EventProblemCode.Ended);
            }

            if (loaded.ChangedAt != changedAt)
            {
                return EventResult.Fail(EventProblemCode.ChangedMeanwhile);
            }

            entity = loaded;
            snapshot = EventSnapshot.Of(loaded);
            entity.Status = EventStatus.Cancelled;
            entity.CancellationReason = text;
            entity.CancelledAt = clock.UtcNow;
            entity.CancelledById = actorId;
            entity.ChangedAt = clock.UtcNow;
            db.BlockedTimes.RemoveRange(await db.BlockedTimes.Where(b => b.EventId == id).ToListAsync(ct));
            await bookings.SyncEventBookingsAsync(db, id, entity.ResponsibleUserId, actorId, entity.Start, entity.End,
                new Dictionary<int, int>(), ct);
            db.EventChanges.Add(HistoryEntry(id, actorId, EventChangeKind.Cancelled, EventHistory.Cancellation(text)));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventCancelled, id, snapshot, null, ct, text);
        if (entity.ResponsibleUserId is { } responsibleId && responsibleId != actorId)
        {
            await emails.SendAsync(Email.EmailTypes.EventCancelled, entity, responsibleId, actorId, ct);
        }

        return new EventResult([], [], id);
    }

    /// <summary>Deletes a cancelled or ended event. Its bookings stay without the link to the event.</summary>
    public async Task<EventResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return EventResult.Fail(EventProblemCode.NotAllowed);
        }

        EventSnapshot snapshot;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var loaded = await db.Events.Include(e => e.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(e => e.Id == id, ct);
            if (loaded is null)
            {
                return EventResult.Fail(EventProblemCode.NotFound);
            }

            if (loaded.Status == EventStatus.Scheduled && loaded.End > clock.Now)
            {
                return EventResult.Fail(EventProblemCode.CancelFirst);
            }

            snapshot = EventSnapshot.Of(loaded);
            db.Events.Remove(loaded);
            await db.SaveChangesAsync(ct);
        }

        await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventDeleted, id, snapshot, null, ct);
        return new EventResult([], [], id);
    }

    /// <summary>History of the event, newest first; null if the event does not exist or the actor lacks permission.</summary>
    public async Task<List<EventHistoryEntry>?> GetHistoryAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (!await db.Events.AnyAsync(e => e.Id == id, ct))
        {
            return null;
        }

        var history = await db.EventChanges.AsNoTracking().Where(c => c.EventId == id)
            .OrderByDescending(c => c.At).ThenByDescending(c => c.Id).ToListAsync(ct);
        var people = await PeopleAsync(db, history.Select(c => c.ActorId), ct);
        return history.Select(c => new EventHistoryEntry(c.Id, c.At, people.GetValueOrDefault(c.ActorId ?? ""), c.Kind, c.Fields)).ToList();
    }

    /// <summary>The user <paramref name="userId"/> for the responsible user field; null if missing or without permission.</summary>
    public async Task<BookingPerson?> GetPersonAsync(ClaimsPrincipal actor, string userId, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await PeopleAsync(db, [userId], ct)).GetValueOrDefault(userId);
    }

    /// <summary>Active users for the responsible user field (see <see cref="UserSearch"/>); empty without permission.</summary>
    public async Task<List<BookingPerson>> SearchUsersAsync(ClaimsPrincipal actor, string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized || !await MayManageAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var users = await db.Users.AsNoTracking()
            .Where(u => !u.IsDeactivated)
            .Matching(normalized)
            .OrderBy(u => u.UserName)
            .Take(UserSearch.MaxResults)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName })
            .ToListAsync(ct);
        return users.Select(u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName))).ToList();
    }

    /// <summary>
    /// Deletes a resource through <see cref="BookingService.DeleteResourceAsync"/>. Its events stay without it: their version changes in
    /// the deletion transaction and each is recorded as changed. Bookings and blocked times of events go with the resource.
    /// </summary>
    public async Task<ResourceResult> DeleteResourceAsync(ClaimsPrincipal actor, int resourceId, CancellationToken ct = default)
    {
        var actorId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
        List<(int Id, EventSnapshot Before, EventSnapshot After)> changed = [];
        var result = await bookings.DeleteResourceAsync(actor, resourceId, async db =>
        {
            var affected = await db.Events.Include(e => e.Resources).ThenInclude(r => r.Resource)
                .Where(e => e.Resources.Any(r => r.ResourceId == resourceId)).ToListAsync(ct);
            foreach (var ev in affected)
            {
                ev.ChangedAt = clock.UtcNow;
                changed.Add((ev.Id, EventSnapshot.Of(ev), EventSnapshot.Of(ev, ev.Resources.Where(r => r.ResourceId != resourceId))));
                var responsible = await UserNameAsync(db, ev.ResponsibleUserId, ct);
                db.EventChanges.Add(HistoryEntry(ev.Id, actorId, EventChangeKind.Changed, EventHistory.Compare(
                    EventHistory.Snapshot(ev, responsible), EventHistory.Snapshot(ev, responsible, ev.Resources.Where(r => r.ResourceId != resourceId)))));
            }
        }, ct);
        if (result.Succeeded)
        {
            foreach (var (id, before, after) in changed)
            {
                await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventChanged, id, after,
                    EventSnapshot.Changes(before, after), ct);
            }
        }

        return result;
    }

    /// <summary>Field problems of <paramref name="input"/> that need no database.</summary>
    public static List<EventProblem> Validate(EventInput input)
    {
        var problems = new List<EventProblem>();
        var name = input.Name?.Trim() ?? "";
        if (name.Length == 0)
        {
            problems.Add(new(EventProblemCode.NameRequired, EventFields.Name));
        }
        else if (name.Length > Event.NameMaxLength)
        {
            problems.Add(new(EventProblemCode.NameTooLong, EventFields.Name));
        }

        if ((input.Description?.Trim().Length ?? 0) > Event.DescriptionMaxLength)
        {
            problems.Add(new(EventProblemCode.DescriptionTooLong, EventFields.Description));
        }

        if (input.End <= input.Start)
        {
            problems.Add(new(EventProblemCode.EndBeforeStart, EventFields.End));
        }

        if (input.Places is < 1 or > Event.MaxPlaces)
        {
            problems.Add(new(EventProblemCode.PlacesOutOfRange, EventFields.Places));
        }

        if (input.Fee is { } fee && (fee < 0 || fee != decimal.Round(fee, 2) || fee > 9_999_999.99m))
        {
            problems.Add(new(EventProblemCode.FeeInvalid, EventFields.Fee));
        }

        if (string.IsNullOrEmpty(input.ResponsibleUserId))
        {
            problems.Add(new(EventProblemCode.ResponsibleRequired, EventFields.Responsible));
        }

        if (input.Resources.Select(r => r.ResourceId).Distinct().Count() != input.Resources.Count)
        {
            problems.Add(new(EventProblemCode.ResourceTwice, EventFields.Resources));
        }

        if (input.Resources.Any(r => r.Instances is < 1 or > Event.MaxInstances))
        {
            problems.Add(new(EventProblemCode.InstancesOutOfRange, EventFields.Resources));
        }

        return problems;
    }

    /// <summary>
    /// A problem per resource whose instances, together with blocked times and bookings of other events, would be exceeded. Ordinary
    /// bookings are not counted; they are conflicts.
    /// </summary>
    private async Task<List<EventProblem>> UnavailableAsync(ApplicationDbContext db, int? id, EventInput input, Dictionary<int, Resource> byId,
        CancellationToken ct)
    {
        var problems = new List<EventProblem>();
        foreach (var r in input.Resources)
        {
            var resource = byId[r.ResourceId];
            var blocked = await db.BlockedTimes.AsNoTracking()
                .Where(b => (id == null || b.EventId != id) && b.Resources.Any(x => x.ResourceId == resource.Id)
                            && b.Start < input.End && (b.End == null || input.Start < b.End))
                .ToListAsync(ct);
            var used = await db.BookingItems.AsNoTracking()
                .Where(i => i.ResourceId == resource.Id)
                .Join(db.Bookings, i => i.BookingId, b => b.Id, (_, b) => b)
                .Where(b => b.EventId != null && b.EventId != id && b.CancelledAt == null && b.Start < input.End && input.Start < b.End)
                .Select(b => new { b.Start, b.End, b.EventId })
                .ToListAsync(ct);
            var others = blocked
                .Select(b => new Occupation(b.Start, b.End ?? DateTime.MaxValue, BlockedTimeConflicts.Blocked(b.Instances, resource.Instances), b.Id, b.EventId))
                .Concat(used.Select(b => new Occupation(b.Start, b.End, 1, EventId: b.EventId)))
                .ToList();
            var blocking = EventAvailability.Blocking(resource.Instances, BlockedTimeConflicts.Blocked(r.Instances, resource.Instances),
                input.Start, input.End, others);
            if (blocking.Count == 0)
            {
                continue;
            }

            var eventIds = blocking.Select(o => o.EventId).OfType<int>().Distinct().ToList();
            var names = await db.Events.AsNoTracking().Where(e => eventIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => (e.Name, e.Start, e.End), ct);
            var seenEvents = new HashSet<int>();
            foreach (var o in blocking)
            {
                BookingProblem detail;
                if (o.EventId is { } eventId)
                {
                    if (!seenEvents.Add(eventId))
                    {
                        continue;
                    }

                    var ev = names[eventId];
                    detail = new BookingProblem(BookingProblemCode.UsedByEvent, resource.Name, From: ev.Start, To: ev.End, Reason: ev.Name);
                }
                else
                {
                    var b = blocked.First(x => x.Id == o.BlockedTimeId);
                    detail = new BookingProblem(b.End is null ? BookingProblemCode.BlockedOpenEnd : BookingProblemCode.Blocked, resource.Name,
                        From: b.Start, To: b.End, Reason: b.Reason);
                }

                problems.Add(new EventProblem(EventProblemCode.Resource, EventFields.Resources, resource.Name, detail));
            }
        }

        return problems;
    }

    /// <summary>
    /// Ordinary bookings that have not ended, are not cancelled and exceed the instances together with the event as in
    /// <paramref name="input"/>, without those that already exceed them without the event or with its stored version
    /// <paramref name="stored"/>. So kept bookings are not listed again.
    /// </summary>
    private async Task<List<BlockedTimeConflict>> ConflictsAsync(ApplicationDbContext db, Event? stored, List<BlockedTime> ownBlockedTimes,
        EventInput input, Dictionary<int, Resource> byId, CancellationToken ct)
    {
        var ids = new HashSet<int>();
        foreach (var r in input.Resources)
        {
            var resource = byId[r.ResourceId];
            var own = ownBlockedTimes.FirstOrDefault(b => b.Resources.Any(x => x.ResourceId == resource.Id))?.Id;
            var conflicting = await blockedTimes.ConflictingAsync(db, own, stored?.Id, resource, input.Start, input.End, r.Instances, ct);
            if (conflicting.Count == 0)
            {
                continue;
            }

            conflicting.ExceptWith(await blockedTimes.ConflictingAsync(db, own, stored?.Id, resource, input.Start, input.End, 0, ct));
            if (stored?.Resources.FirstOrDefault(x => x.ResourceId == resource.Id) is { } before)
            {
                conflicting.ExceptWith(await blockedTimes.ConflictingAsync(db, own, stored.Id, resource, stored.Start, stored.End,
                    before.Instances, ct));
            }

            ids.UnionWith(conflicting);
        }

        return await BlockedTimeService.DescribeAsync(db, ids, ct);
    }

    /// <summary>One blocked time per blocked resource with the event's period and name; others of the event are removed.</summary>
    private void SyncBlockedTimes(ApplicationDbContext db, Event ev, List<BlockedTime> existing, string actorId)
    {
        foreach (var r in ev.Resources)
        {
            var blockedTime = existing.FirstOrDefault(b => b.Resources.Any(x => x.ResourceId == r.ResourceId));
            if (r.Mode != EventResourceMode.Block)
            {
                if (blockedTime is not null)
                {
                    db.BlockedTimes.Remove(blockedTime);
                }

                continue;
            }

            if (blockedTime is null)
            {
                blockedTime = new BlockedTime
                {
                    EventId = ev.Id,
                    CreatedById = actorId,
                    CreatedAt = clock.UtcNow,
                    Resources = [new BlockedTimeResource { ResourceId = r.ResourceId }],
                };
                db.BlockedTimes.Add(blockedTime);
            }

            (blockedTime.Start, blockedTime.End, blockedTime.Instances, blockedTime.Reason) = (ev.Start, ev.End, r.Instances, ev.Name);
            blockedTime.ChangedAt = clock.UtcNow;
        }

        db.BlockedTimes.RemoveRange(existing.Where(b => !ev.Resources.Any(r => b.Resources.Any(x => x.ResourceId == r.ResourceId))));
    }

    private EventChange HistoryEntry(int eventId, string? actorId, EventChangeKind kind, List<EventFieldChange> fields) =>
        new() { EventId = eventId, At = clock.UtcNow, ActorId = actorId, Kind = kind, Fields = fields };

    private static Dictionary<int, int> UsedCounts(Event ev) =>
        ev.Resources.Where(r => r.Mode == EventResourceMode.Use)
            .ToDictionary(r => r.ResourceId, r => BlockedTimeConflicts.Blocked(r.Instances, r.Resource!.Instances));

    private async Task<List<EventSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<Event> query, CancellationToken ct)
    {
        var list = await query.Include(e => e.Resources).ThenInclude(r => r.Resource).ToListAsync(ct);
        var people = await PeopleAsync(db, list.SelectMany(e => new[] { e.ResponsibleUserId, e.CreatedById }), ct);
        var now = clock.Now;
        return list.Select(e => new EventSummary(e.Id, e.Name, e.Description, e.Start, e.End, e.Places, e.Fee,
                people.GetValueOrDefault(e.ResponsibleUserId ?? ""),
                e.Resources.OrderBy(r => r.Resource!.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(r => new EventResourceSummary(r.ResourceId, r.Resource!.Name, r.Mode, r.Instances, r.Resource.Instances)).ToList(),
                e.Status, e.CancellationReason, people.GetValueOrDefault(e.CreatedById ?? ""), e.ChangedAt,
                e.Status == EventStatus.Scheduled && e.Start <= now && now < e.End, e.End <= now))
            .ToList();
    }

    private static async Task<string> UserNameAsync(ApplicationDbContext db, string? id, CancellationToken ct) =>
        id is null ? "" : await db.Users.Where(u => u.Id == id).Select(u => u.UserName).FirstOrDefaultAsync(ct) ?? "";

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
        && await permissions.HasPermissionAsync(userId, Permissions.ManageEvents, ct);

    private static string UserId(ClaimsPrincipal actor) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("The actor has no user id.");
}
