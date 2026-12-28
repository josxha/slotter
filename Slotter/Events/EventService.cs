using Slotter.Localization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Budgets;

namespace Slotter.Events;

/// <summary>A resource of an event to save. <see cref="Instances"/> null = all.</summary>
public sealed record EventResourceInput(int ResourceId, EventResourceMode Mode, int? Instances);

/// <summary>A registration question to save. <see cref="MaxLength"/> only for text; <see cref="Choices"/> only for select.</summary>
public sealed record EventQuestionInput(
    string? Label,
    BookingAttributeType Type,
    bool Required,
    int? MaxLength = null,
    IReadOnlyList<string>? Choices = null,
    string? Url = null);

/// <summary>Registration settings to save. <see cref="RoleIds"/> only count for <see cref="EventRegistrationAccess.Roles"/>.</summary>
public sealed record EventRegistrationInput(
    bool Enabled,
    EventRegistrationAccess Access = EventRegistrationAccess.AllUsers,
    IReadOnlyList<string>? RoleIds = null,
    IReadOnlyList<string>? CompletionRoleIds = null,
    IReadOnlyList<EventQuestionInput>? Questions = null,
    int? MinimumParticipants = null,
    EventLead? MinimumLead = null,
    int? RequiredQuizId = null)
{
    public static readonly EventRegistrationInput Off = new(false);
}

/// <summary>Values of an event to save. <see cref="Fee"/> null = free. <see cref="Registration"/> null = registration off.</summary>
public sealed record EventInput(
    string? Name,
    string? Description,
    DateTime Start,
    DateTime End,
    int? Places,
    decimal? Fee,
    string? ResponsibleUserId,
    IReadOnlyList<EventResourceInput> Resources,
    EventRegistrationInput? Registration = null,
    int? BudgetId = null)
{
    /// <summary>Translations of name and description by culture (see <see cref="Localization.ITranslatable"/>).</summary>
    public IReadOnlyDictionary<string, Localization.ContentTranslation> Translations { get; init; } = new Dictionary<string, Localization.ContentTranslation>();
}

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
    InstancesExceedResource,
    InstancesOutOfRange,

    /// <summary>The start of a new event lies in the past.</summary>
    StartInPast,

    /// <summary>A change tried to move start or end of a stored event.</summary>
    PeriodFixed,

    /// <summary>A used or blocked resource is not available; <see cref="EventProblem.Detail"/> says why.</summary>
    Resource,
    ReasonRequired,
    ReasonTooLong,

    /// <summary>A scheduled event that has not ended must be cancelled before it is deleted.</summary>
    CancelFirst,

    /// <summary>Registration access "selected roles" without a role, or a role that does not exist.</summary>
    AccessRolesRequired,
    RoleNotFound,

    /// <summary>The required quiz does not exist (any more).</summary>
    QuizNotFound,

    /// <summary>A completion role is a built-in role.</summary>
    CompletionRoleBuiltIn,

    /// <summary>The acting user is not a member of a completion role they add.</summary>
    CompletionRoleNotHeld,

    /// <summary>The responsible user is not a member of a completion role.</summary>
    CompletionRoleNotHeldByResponsible,
    TooManyQuestions,
    QuestionLabelRequired,
    QuestionLabelTooLong,
    QuestionMaxLengthOutOfRange,
    QuestionChoicesInvalid,
    QuestionUrlInvalid,

    /// <summary>Places below the registered participants.</summary>
    PlacesBelowRegistrations,

    /// <summary>The budget cannot take the event; <see cref="EventProblem.Detail"/> says why.</summary>
    Budget,

    /// <summary>Registration turned off while participants are registered.</summary>
    RegistrationsExist,

    /// <summary>Duration of an event template outside 1 minute to 365 days.</summary>
    DurationOutOfRange,

    /// <summary>Minimum number of participants below 1 or not below the places; <see cref="EventProblem.Count"/> is the highest allowed.</summary>
    MinimumOutOfRange,

    /// <summary>A minimum number of participants without deadline.</summary>
    DeadlineRequired,
    DeadlineOutOfRange,

    /// <summary>A set or changed minimum whose deadline has already passed.</summary>
    DeadlinePassed,

    /// <summary>A minimum number of participants with registration off.</summary>
    MinimumWithoutRegistration,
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
    public const string Registration = "Registration";
    public const string RegistrationAccess = "RegistrationAccess";
    public const string CompletionRole = "CompletionRole";
    public const string Questions = "Questions";
    public const string Duration = "Duration";
    public const string Budget = "Budget";
    public const string Minimum = "Minimum";
    public const string MinimumLead = "MinimumLead";
    public const string RequiredQuiz = "RequiredQuiz";

    /// <summary>Field of the question at 0-based <paramref name="index"/>.</summary>
    public static string Question(int index) => $"Question{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
}

/// <param name="Resource">The resource for <see cref="EventProblemCode.InstancesOutOfRange"/>.</param>
/// <param name="Detail">For <see cref="EventProblemCode.Resource"/>: a booking problem naming the resource and the cause.</param>
/// <param name="Count">Number for the message where it depends on the data, e.g. the instances of <see cref="Resource"/>.</param>
public sealed record EventProblem(EventProblemCode Code, string Field = EventFields.General, string? Resource = null, BookingProblem? Detail = null,
    int? Count = null);

/// <summary>
/// Outcome of an operation. Problems: nothing saved. Conflicts without problems: nothing saved, the caller asks keep or cancel per
/// booking and saves again with the choices. Otherwise <see cref="Id"/> is the event.
/// </summary>
public sealed record EventResult(IReadOnlyList<EventProblem> Problems, IReadOnlyList<BlockedTimeConflict> Conflicts, int? Id = null)
{
    public bool Succeeded => Problems.Count == 0 && Conflicts.Count == 0;

    public static EventResult Fail(EventProblemCode code, string field = EventFields.General) => new([new EventProblem(code, field)], []);
}

/// <summary>
/// Filter of the management list: events overlapping <paramref name="From"/>–<paramref name="To"/> (whole days). Null means no limit,
/// unlike <see cref="EventOverviewFilter"/>, where a null From means today.
/// </summary>
public sealed record EventListFilter(DateOnly? From = null, DateOnly? To = null, bool ShowCancelled = false);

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
    bool HasEnded) : Localization.ITranslatable
{
    public Dictionary<string, Localization.ContentTranslation> Translations { get; init; } = [];

    public bool RegistrationEnabled { get; init; }

    public EventRegistrationAccess RegistrationAccess { get; init; }

    public IReadOnlyList<string> RegistrationRoleIds { get; init; } = [];

    public IReadOnlyList<string> CompletionRoleIds { get; init; } = [];

    public IReadOnlyList<EventQuestion> Questions { get; init; } = [];

    /// <summary>Budget the event is on (spec budgets, "Events on a budget"); null if none.</summary>
    public int? BudgetId { get; init; }

    public string? BudgetName { get; init; }

    /// <summary>Registrations with status registered.</summary>
    public int Registered { get; init; }

    /// <summary>Users on the waiting list.</summary>
    public int Waiting { get; init; }

    /// <summary>Minimum number of participants; null if none.</summary>
    public int? MinimumParticipants { get; init; }

    public EventLead? MinimumLead { get; init; }

    /// <summary>Quiz participants must have passed; null if none.</summary>
    public int? RequiredQuizId { get; init; }

    /// <summary>Cancelled by the system; <see cref="CancellationReason"/> is null then.</summary>
    public bool CancelledAutomatically { get; init; }

    /// <summary>Scheduled and not ended: may be changed and cancelled.</summary>
    public bool IsChangeable => Status == EventStatus.Scheduled && !HasEnded;
}

/// <summary>A role for the registration settings of an event.</summary>
public sealed record EventRoleChoice(string Id, string Name, bool CanPassOn);

/// <param name="Actor">Null after that account was deleted.</param>
public sealed record EventHistoryEntry(int Id, DateTime At, BookingPerson? Actor, EventChangeKind Kind, IReadOnlyList<EventFieldChange> Fields);

/// <summary>
/// Manages events. Every method requires "manage events" or the administrator role. Used resources become bookings of the event
/// without a user, blocked resources blocked times (see <see cref="BookingService.SyncEventBookingsAsync"/>). Writes run under the
/// database write lock (<see cref="Slotter.Data.WriteLock"/>), so availability, conflicts and the save see the same data.
/// </summary>
public sealed class EventService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    ResourceService resources,
    BookingService bookings,
    BlockedTimeService blockedTimes,
    EventEmailSender emails,
    EventRegistrationService registrations,
    RegistrationEmailSender registrationEmails,
    LocalClock clock,
    IEventRecorder events,
    IOptions<Configuration.AppOptions> app,
    Microsoft.Extensions.Localization.IStringLocalizer<Resources.AppStrings> localizer,
    ILogger<EventService> logger)
{
    /// <summary>Violations of the booking rules that apply to used resources; slots, minimum duration and options do not.</summary>
    private static readonly HashSet<BookingViolation> UseViolations =
        [BookingViolation.NoAccess, BookingViolation.SelfBookingNotAllowed, BookingViolation.OutsideOpeningHours, BookingViolation.UserNotFound, BookingViolation.NotBookable];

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
        var query = db.Events.AsNoTracking();
        if (!filter.ShowCancelled)
        {
            query = query.Where(e => e.Status == EventStatus.Scheduled);
        }

        if (filter.From is { } from)
        {
            var start = from.ToDateTime(TimeOnly.MinValue);
            query = query.Where(e => e.End > start);
        }

        if (filter.To is { } to)
        {
            var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(e => e.Start < end);
        }

        return await SummariesAsync(db, query.OrderBy(e => e.Start).ThenBy(e => e.Id), ct);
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
        var (translations, translationProblems) = NormalizeTranslations(input.Translations, app.Value.ContentLanguage);
        problems.AddRange(translationProblems);
        if (problems.Count > 0)
        {
            return new EventResult(problems, []);
        }

        var actorId = UserId(actor);
        var responsibleId = input.ResponsibleUserId!;
        var resourceIds = input.Resources.Select(r => r.ResourceId).Distinct().ToList();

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
        Dictionary<string, List<string>>? historyBefore = null;
        List<EventFieldChange> changedFields = [];
        string? previousResponsible = null;
        List<EventRegistration> closed = [];
        List<EventRegistration> promoted = [];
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
                new EventProblem(EventProblemCode.Resource, EventFields.Resources, byId[x.ResourceId].LocalName(),
                    new BookingProblem(BookingProblemCode.ResourceRule, byId[x.ResourceId].LocalName(), x.Issue))));
            problems.AddRange(InstanceProblems(input.Resources, byId));

            var registration = input.Registration ?? EventRegistrationInput.Off;
            var accessRoleIds = AccessRoleIds(registration);
            if (accessRoleIds.Count > 0
                && await db.Roles.CountAsync(r => accessRoleIds.Contains(r.Id), ct) != accessRoleIds.Count)
            {
                problems.Add(new EventProblem(EventProblemCode.RoleNotFound, EventFields.RegistrationAccess));
            }

            if (await QuizProblemAsync(db, registration, ct) is { } quizProblem)
            {
                problems.Add(quizProblem);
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

                // The period is fixed once saved: participants agreed to it. A new date means cancel and create a new event.
                if (input.Start != loaded.Start || input.End != loaded.End)
                {
                    return EventResult.Fail(EventProblemCode.PeriodFixed, EventFields.Start);
                }

                await db.Entry(loaded).Collection(e => e.RegistrationRoles).LoadAsync(ct);
                await db.Entry(loaded).Collection(e => e.CompletionRoles).LoadAsync(ct);
                await db.Entry(loaded).Collection(e => e.Questions).LoadAsync(ct);
                entity = loaded;
                previousResponsible = loaded.ResponsibleUserId;
                historyBefore = EventHistory.Snapshot(loaded, loaded.ResponsibleUserId, await RoleNamesAsync(db, ct), await BudgetNameAsync(db, loaded.BudgetId, ct));
            }
            else
            {
                entity = new Event { CreatedById = actorId, CreatedAt = clock.UtcNow, Status = EventStatus.Scheduled };
            }

            if (id is null && input.Start < clock.Now)
            {
                problems.Add(new EventProblem(EventProblemCode.StartInPast, EventFields.Start));
            }

            if (EventMinimum.DeadlinePassed(input.Start, registration.MinimumParticipants, registration.MinimumLead,
                    id is null ? null : entity.MinimumParticipants, id is null ? null : entity.MinimumLead, clock.UtcNow, clock.Zone))
            {
                problems.Add(new EventProblem(EventProblemCode.DeadlinePassed, EventFields.MinimumLead));
            }

            problems.AddRange(await RegistrationProblemsAsync(db, actorId, responsibleId, id is null ? null : entity, registration, input.Places, ct));
            problems.AddRange(await BudgetProblemsAsync(db, id is null ? null : entity, input, responsibleId, byId, ct));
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
            entity.Translations = translations;
            entity.Start = input.Start;
            entity.End = input.End;
            entity.Places = input.Places;
            entity.Fee = input.Fee;
            entity.ResponsibleUserId = responsibleId;
            entity.BudgetId = input.BudgetId;
            entity.ChangedAt = clock.UtcNow;
            ApplyRegistration(entity, registration, accessRoleIds);
            entity.Resources.RemoveAll(e => !input.Resources.Any(r => r.ResourceId == e.ResourceId && r.Mode == e.Mode));
            foreach (var r in input.Resources)
            {
                var row = entity.Resources.FirstOrDefault(e => e.ResourceId == r.ResourceId && e.Mode == r.Mode);
                if (row is null)
                {
                    row = new EventResource { ResourceId = r.ResourceId, Mode = r.Mode };
                    entity.Resources.Add(row);
                }

                (row.Instances, row.Resource) = (r.Instances, byId[r.ResourceId]);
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
            await bookings.SyncEventBookingsAsync(db, entity.Id, actorId, entity.Start, entity.End, UsedCounts(entity), ct, entity.BudgetId);
            var historyAfter = EventHistory.Snapshot(entity, responsibleId, await RoleNamesAsync(db, ct), await BudgetNameAsync(db, entity.BudgetId, ct));
            if (historyBefore is null)
            {
                db.EventChanges.Add(HistoryEntry(entity.Id, actorId, EventChangeKind.Created, []));
            }
            else if ((changedFields = EventHistory.Compare(historyBefore, historyAfter)).Count > 0)
            {
                db.EventChanges.Add(HistoryEntry(entity.Id, actorId, EventChangeKind.Changed, changedFields));
            }

            if (historyBefore is not null)
            {
                // More or no places fill free places from the waiting list; registration off ends it.
                closed = entity.RegistrationEnabled ? [] : await registrations.EndWaitingListAsync(db, entity.Id, ct);
                promoted = await registrations.PromoteAsync(db, entity.Id, ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        // The log's changes come from the history entry, so both name the same fields.
        if (historyBefore is null)
        {
            await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventCreated, entity.Id, EventSnapshot.Of(entity), null, ct);
        }
        else if (changedFields.Count > 0)
        {
            await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventChanged, entity.Id, EventSnapshot.Of(entity),
                EventHistory.LogChanges(changedFields), ct);
        }

        await bookings.NotifyBlockedTimeCancellationsAsync(actor, cancelled, new BlockedTimeCause(entity.Start, entity.End, entity.Name, entity.Translations), ct);
        await registrations.NotifyClosedAsync(actor, entity, closed, ct);
        await registrations.NotifyPromotedAsync(actor, promoted, ct);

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

            var cancellation = await CancelInTransactionAsync(db, loaded, actorId, text, ct);
            await tx.CommitAsync(ct);
            await NotifyCancelledAsync(actor, cancellation, ct);
        }

        return new EventResult([], [], id);
    }

    /// <summary>
    /// Cancels every scheduled event whose minimum number of participants is not reached at its deadline (spec event-minimum-participants)
    /// and marks those that reached it as checked. Called every minute; returns the number of cancelled events.
    /// </summary>
    public async Task<int> CancelBelowMinimumAsync(CancellationToken ct = default)
    {
        var now = clock.Now;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        // Read without the write lock first; most minutes have nothing to do. The deadline depends on the unit, so it is checked in memory.
        var candidates = await db.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Scheduled && e.MinimumParticipants != null && e.MinimumCheckedAt == null && e.Start > now)
            .Select(e => new { e.Id, e.Start, e.MinimumParticipants, e.MinimumLeadAmount, e.MinimumLeadUnit }).ToListAsync(ct);
        var due = candidates.Where(e => e.MinimumLeadAmount is { } amount && e.MinimumLeadUnit is { } unit
            && EventMinimum.IsDue(e.Start, e.MinimumParticipants, new EventLead(amount, unit), clock.UtcNow, clock.Zone)).Select(e => e.Id).ToList();
        var count = 0;
        foreach (var id in due)
        {
            try
            {
                if (await CheckMinimumAsync(db, id, ct) is { } cancellation)
                {
                    await NotifyCancelledAsync(null, cancellation, ct);
                    count++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The next minute tries this event again; the other due events must not wait for it.
                logger.LogError(ex, "Checking the minimum of participants of event {EventId} failed.", id);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        return count;
    }

    /// <summary>
    /// Checks the minimum of event <paramref name="id"/> again under the write lock, as a registration or a change may have come in
    /// meanwhile: marks a reached minimum as checked, cancels the event otherwise. Returns the committed cancellation, or null.
    /// </summary>
    private async Task<Cancellation?> CheckMinimumAsync(ApplicationDbContext db, int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ev = await db.Events.Include(e => e.Resources).ThenInclude(r => r.Resource).FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev is not { Status: EventStatus.Scheduled, MinimumParticipants: { } minimum, MinimumCheckedAt: null }
            || !EventMinimum.IsDue(ev.Start, minimum, ev.MinimumLead, clock.UtcNow, clock.Zone))
        {
            return null;
        }

        Cancellation? cancellation = null;
        var registered = await db.EventRegistrations.CountAsync(r => r.EventId == id && r.Status == EventRegistrationStatus.Registered, ct);
        if (registered >= minimum)
        {
            ev.MinimumCheckedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        else
        {
            cancellation = await CancelInTransactionAsync(db, ev, null, null, ct);
        }

        await tx.CommitAsync(ct);
        return cancellation;
    }

    /// <summary>What a cancellation needs for its log entry and emails after the transaction.</summary>
    private sealed record Cancellation(Event Event, EventSnapshot Snapshot, List<EventRegistration> Participants, string? ActorId, string? Reason);

    /// <summary>
    /// Cancels <paramref name="ev"/> inside the caller's transaction and saves: status, blocked times, bookings, registrations, history.
    /// <paramref name="actorId"/> null = automatic cancellation (minimum not reached); <paramref name="reason"/> is null then.
    /// </summary>
    private async Task<Cancellation> CancelInTransactionAsync(ApplicationDbContext db, Event ev, string? actorId, string? reason, CancellationToken ct)
    {
        var snapshot = EventSnapshot.Of(ev);
        var automatic = actorId is null;
        ev.Status = EventStatus.Cancelled;
        ev.CancellationReason = reason;
        ev.CancelledAutomatically = automatic;
        ev.CancelledAt = clock.UtcNow;
        ev.CancelledById = actorId;
        ev.ChangedAt = clock.UtcNow;
        db.BlockedTimes.RemoveRange(await db.BlockedTimes.Where(b => b.EventId == ev.Id).ToListAsync(ct));
        await bookings.SyncEventBookingsAsync(db, ev.Id, actorId, ev.Start, ev.End, new Dictionary<int, int>(), ct);
        db.EventChanges.Add(automatic
            ? HistoryEntry(ev.Id, null, EventChangeKind.AutoCancelled, [])
            : HistoryEntry(ev.Id, actorId, EventChangeKind.Cancelled, EventHistory.Cancellation(reason!)));
        var participants = await registrations.CancelAllAsync(db, ev.Id, actorId, reason, ct);
        // One time for the event and the registrations it ends, so pages can tell these from earlier cancellations.
        participants.ForEach(r => r.CancelledAt = ev.CancelledAt);
        await db.SaveChangesAsync(ct);
        return new Cancellation(ev, snapshot, participants, actorId, reason);
    }

    /// <summary>Event log entry and emails of a committed cancellation; <paramref name="actor"/> null for an automatic one.</summary>
    private async Task NotifyCancelledAsync(ClaimsPrincipal? actor, Cancellation c, CancellationToken ct)
    {
        var ev = c.Event;
        if (actor is null)
        {
            await EventLogEntries.RecordAsync(events, null, EventTypes.Resources.EventCancelledAutomatically, ev.Id, c.Snapshot, null, ct);
        }
        else
        {
            await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventCancelled, ev.Id, c.Snapshot, null, ct, c.Reason);
        }

        await registrationEmails.SendCancelledAsync(ev, c.Participants, c.Reason, ct);
        await registrations.RecordWaitingListLeftAsync(actor, ev, c.Participants.Where(r => r.Status == EventRegistrationStatus.WaitingEnded),
            c.Reason ?? EventFormat.CancellationReason(null, true, localizer), ct);
        if (ev.ResponsibleUserId is { } responsibleId && responsibleId != c.ActorId)
        {
            await emails.SendAsync(Email.EmailTypes.EventCancelled, ev, responsibleId, c.ActorId, ct);
        }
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
        var responsible = await ResponsibleNamesAsync(db, history, ct);
        return history.Select(c => new EventHistoryEntry(c.Id, c.At, people.GetValueOrDefault(c.ActorId ?? ""), c.Kind,
            c.Fields.Select(f => f.Field == EventHistory.Responsible
                ? f with { Before = f.Before.Select(l => responsible[l]).ToList(), After = f.After.Select(l => responsible[l]).ToList() }
                : f).ToList())).ToList();
    }

    /// <summary>
    /// Roles for the registration settings, sorted by name, without roles holding all permissions; <see cref="EventRoleChoice.CanPassOn"/>
    /// marks roles the actor is a member of and thus may select as completion role (never a role with implicit members). Empty without permission.
    /// </summary>
    public async Task<List<EventRoleChoice>> GetRoleChoicesAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await MayManageOrTemplatesAsync(actor, ct))
        {
            return [];
        }

        var actorId = UserId(actor);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = (await db.Roles.AsNoTracking().ToListAsync(ct)).Where(r => !BuiltInRoles.HoldsAllPermissions(r.Id)).ToList();
        // Real membership, as the save checks it; a view as roles does not change which completion roles may be granted.
        var held = await db.RoleIdsOfAsync(actorId, ct);
        return roles
            .Select(r => new EventRoleChoice(r.Id, r.Name ?? r.Id, !BuiltInRoles.HasImplicitMembers(r.Id) && held.Contains(r.Id)))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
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
        return await UserSearch.ActivePeopleAsync(db, normalized, ct);
    }

    /// <summary>
    /// Deletes a resource through <see cref="BookingService.DeleteResourceAsync"/>. Its events stay without it: their version changes in
    /// the deletion transaction and each, also cancelled and ended ones, gets a changed history entry and event log entry, since its
    /// resource list changes. Bookings and blocked times of events go with the resource.
    /// </summary>
    public async Task<ResourceResult> DeleteResourceAsync(ClaimsPrincipal actor, int resourceId, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        List<(int Id, EventSnapshot After, List<EventFieldChange> Fields)> changed = [];
        var result = await bookings.DeleteResourceAsync(actor, resourceId, async db =>
        {
            var affected = await db.Events.Include(e => e.Resources).ThenInclude(r => r.Resource)
                .Where(e => e.Resources.Any(r => r.ResourceId == resourceId)).ToListAsync(ct);
            foreach (var ev in affected)
            {
                ev.ChangedAt = clock.UtcNow;
                var fields = EventHistory.ResourceRemoved(ev, resourceId);
                changed.Add((ev.Id, EventSnapshot.Of(ev, ev.Resources.Where(r => r.ResourceId != resourceId)), fields));
                db.EventChanges.Add(HistoryEntry(ev.Id, actorId, EventChangeKind.Changed, fields));
            }
        }, ct);
        if (result.Succeeded)
        {
            foreach (var (id, after, fields) in changed)
            {
                await EventLogEntries.RecordAsync(events, actor, EventTypes.Resources.EventChanged, id, after, EventHistory.LogChanges(fields), ct);
            }
        }

        return result;
    }

    /// <summary>Instances above those of a resource, alone or used and blocked together.</summary>
    internal static List<EventProblem> InstanceProblems(IReadOnlyList<EventResourceInput> input, Dictionary<int, Resource> byId)
    {
        var problems = new List<EventProblem>();
        foreach (var r in input.Where(r => r.Instances > byId[r.ResourceId].Instances))
        {
            problems.Add(new EventProblem(EventProblemCode.InstancesOutOfRange, EventFields.Resources, byId[r.ResourceId].LocalName()));
        }

        foreach (var group in input.GroupBy(r => r.ResourceId)
                     .Where(g => g.Count() > 1 && g.All(r => r.Instances is null || r.Instances <= byId[g.Key].Instances)))
        {
            var resource = byId[group.Key];
            if (group.Sum(r => r.Instances ?? resource.Instances) > resource.Instances)
            {
                problems.Add(new EventProblem(EventProblemCode.InstancesExceedResource, EventFields.Resources, resource.LocalName(),
                    Count: resource.Instances));
            }
        }

        return problems;
    }

    /// <summary>Trimmed translations of name and description and their length problems at <c>Name:de</c>/<c>Description:de</c>.</summary>
    public static (Dictionary<string, Localization.ContentTranslation>, List<EventProblem>) NormalizeTranslations(
        IReadOnlyDictionary<string, Localization.ContentTranslation> translations, string contentLanguage)
    {
        var (clean, problems) = Localization.TranslationRules.Normalize(translations, contentLanguage, Event.NameMaxLength, Event.DescriptionMaxLength);
        return (clean, problems.Select(p => p.Field == Localization.TranslationRules.NameField
            ? new EventProblem(EventProblemCode.NameTooLong, Localization.TranslationRules.Key(EventFields.Name, p.Culture))
            : new EventProblem(EventProblemCode.DescriptionTooLong, Localization.TranslationRules.Key(EventFields.Description, p.Culture))).ToList());
    }

    /// <summary>Field problems of <paramref name="input"/> that need no database.</summary>
    public static List<EventProblem> Validate(EventInput input)
    {
        var problems = ValidateFields(input.Name, input.Description, input.Places, input.Fee, input.Resources, input.Registration);
        if (input.End <= input.Start)
        {
            problems.Add(new(EventProblemCode.EndBeforeStart, EventFields.End));
        }

        if (string.IsNullOrEmpty(input.ResponsibleUserId))
        {
            problems.Add(new(EventProblemCode.ResponsibleRequired, EventFields.Responsible));
        }

        return problems;
    }

    /// <summary>
    /// Field problems that need neither the database nor a period nor a responsible user; shared by events and event templates.
    /// </summary>
    public static List<EventProblem> ValidateFields(string? name, string? description, int? places, decimal? fee,
        IReadOnlyList<EventResourceInput> resources, EventRegistrationInput? registration)
    {
        var problems = new List<EventProblem>();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            problems.Add(new(EventProblemCode.NameRequired, EventFields.Name));
        }
        else if (trimmed.Length > Event.NameMaxLength)
        {
            problems.Add(new(EventProblemCode.NameTooLong, EventFields.Name));
        }

        if ((description?.Trim().Length ?? 0) > Event.DescriptionMaxLength)
        {
            problems.Add(new(EventProblemCode.DescriptionTooLong, EventFields.Description));
        }

        if (places is < 1 or > Event.MaxPlaces)
        {
            problems.Add(new(EventProblemCode.PlacesOutOfRange, EventFields.Places));
        }

        if (fee is { } f && (f < 0 || f != decimal.Round(f, 2) || f > 9_999_999.99m))
        {
            problems.Add(new(EventProblemCode.FeeInvalid, EventFields.Fee));
        }

        if (resources.Select(r => (r.ResourceId, r.Mode)).Distinct().Count() != resources.Count)
        {
            problems.Add(new(EventProblemCode.ResourceTwice, EventFields.Resources));
        }

        if (resources.Any(r => r.Instances is < 1 or > Event.MaxInstances))
        {
            problems.Add(new(EventProblemCode.InstancesOutOfRange, EventFields.Resources));
        }

        var settings = registration ?? EventRegistrationInput.Off;
        problems.AddRange(ValidateRegistration(settings));
        if (settings.Enabled)
        {
            problems.AddRange(EventMinimum.Validate(settings.MinimumParticipants, settings.MinimumLead, places));
        }
        else if (settings.MinimumParticipants is not null)
        {
            problems.Add(new(EventProblemCode.MinimumWithoutRegistration, EventFields.Minimum));
        }

        return problems;
    }

    /// <summary>Field problems of registration settings that need no database. Settings are ignored while registration is off.</summary>
    public static List<EventProblem> ValidateRegistration(EventRegistrationInput registration)
    {
        var problems = new List<EventProblem>();
        if (!registration.Enabled)
        {
            return problems;
        }

        if (registration.Access == EventRegistrationAccess.Roles && AccessRoleIds(registration).Count == 0)
        {
            problems.Add(new(EventProblemCode.AccessRolesRequired, EventFields.RegistrationAccess));
        }

        var questions = registration.Questions ?? [];
        if (questions.Count > EventQuestion.MaxCount)
        {
            problems.Add(new(EventProblemCode.TooManyQuestions, EventFields.Questions));
            return problems;
        }

        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            var field = EventFields.Question(i);
            var label = q.Label?.Trim() ?? "";
            if (label.Length == 0)
            {
                problems.Add(new(EventProblemCode.QuestionLabelRequired, field));
            }
            else if (label.Length > EventQuestion.LabelMaxLength)
            {
                problems.Add(new(EventProblemCode.QuestionLabelTooLong, field));
            }

            if (q.Type == BookingAttributeType.Text && q.MaxLength is < 1 or > EventQuestion.MaxTextLength)
            {
                problems.Add(new(EventProblemCode.QuestionMaxLengthOutOfRange, field));
            }

            if (q.Type == BookingAttributeType.Checklist)
            {
                // Checklists are feedback on a resource, not a registration question.
                problems.Add(new(EventProblemCode.QuestionChoicesInvalid, field));
            }

            if (q.Type == BookingAttributeType.Select)
            {
                var choices = CleanChoices(q.Choices);
                if (choices.Count is 0 or > EventQuestion.MaxChoices || choices.Count != choices.Distinct(StringComparer.Ordinal).Count()
                    || choices.Any(c => c.Length > EventQuestion.LabelMaxLength))
                {
                    problems.Add(new(EventProblemCode.QuestionChoicesInvalid, field));
                }
            }

            if (BookingAttributeRules.Clean(q.Url) is { } url
                && (url.Length > EventQuestion.UrlMaxLength || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            {
                problems.Add(new(EventProblemCode.QuestionUrlInvalid, field));
            }
        }

        return problems;
    }

    /// <summary>
    /// Problems of registration settings that need the database: completion roles (exist, not built in, held by the actor and
    /// the responsible user; only added roles, all roles when the responsible user changes) and registered participants
    /// (places, registration off). <paramref name="responsibleId"/> null (a template without responsible user) skips that check.
    /// </summary>
    internal static async Task<List<EventProblem>> RegistrationProblemsAsync(ApplicationDbContext db, string actorId, string? responsibleId,
        Event? stored, EventRegistrationInput registration, int? places, CancellationToken ct)
    {
        var problems = await CompletionRoleProblemsAsync(db, actorId, responsibleId,
            stored?.CompletionRoles.Select(r => r.RoleId).ToHashSet() ?? [], stored is not null && stored.ResponsibleUserId != responsibleId,
            registration, ct);
        if (stored is not null)
        {
            var registered = await db.EventRegistrations.CountAsync(r => r.EventId == stored.Id && r.Status == EventRegistrationStatus.Registered, ct);
            if (registered > 0 && !registration.Enabled)
            {
                problems.Add(new(EventProblemCode.RegistrationsExist, EventFields.Registration));
            }
            else if (places is { } p && registered > p)
            {
                problems.Add(new(EventProblemCode.PlacesBelowRegistrations, EventFields.Places));
            }
        }

        return problems;
    }

    /// <summary>
    /// Completion role problems: roles exist and are not built in; <paramref name="storedRoles"/> that stay need no check unless the
    /// responsible user changed; added roles are held by the actor; checked roles by the responsible user (null skips that).
    /// </summary>
    internal static async Task<List<EventProblem>> CompletionRoleProblemsAsync(ApplicationDbContext db, string actorId, string? responsibleId,
        IReadOnlySet<string> storedRoles, bool responsibleChanged, EventRegistrationInput registration, CancellationToken ct)
    {
        var problems = new List<EventProblem>();
        var check = CompletionRoleIds(registration).Where(r => responsibleChanged || !storedRoles.Contains(r)).ToList();
        if (check.Count > 0)
        {
            var roles = await db.Roles.AsNoTracking().Where(r => check.Contains(r.Id)).ToListAsync(ct);
            var added = check.Where(r => !storedRoles.Contains(r)).ToHashSet();
            if (roles.Count < check.Count)
            {
                problems.Add(new(EventProblemCode.RoleNotFound, EventFields.CompletionRole));
            }
            else if (roles.Any(r => BuiltInRoles.IsBuiltIn(r.Id)))
            {
                problems.Add(new(EventProblemCode.CompletionRoleBuiltIn, EventFields.CompletionRole));
            }
            else if (!await HoldsAllAsync(db, actorId, added, ct))
            {
                problems.Add(new(EventProblemCode.CompletionRoleNotHeld, EventFields.CompletionRole));
            }
            else if (responsibleId is not null && !await HoldsAllAsync(db, responsibleId, check, ct))
            {
                problems.Add(new(EventProblemCode.CompletionRoleNotHeldByResponsible, EventFields.CompletionRole));
            }
        }

        return problems;
    }

    /// <summary>Whether <paramref name="userId"/> is a member of every role in <paramref name="roleIds"/>; permissions do not count.</summary>
    private static async Task<bool> HoldsAllAsync(ApplicationDbContext db, string? userId, ICollection<string> roleIds, CancellationToken ct) =>
        roleIds.Count == 0
        || (userId is not null && await db.UserRoles.CountAsync(ur => ur.UserId == userId && roleIds.Contains(ur.RoleId), ct) == roleIds.Count);

    internal static List<string> CompletionRoleIds(EventRegistrationInput registration) =>
        registration.Enabled
            ? (registration.CompletionRoleIds ?? []).Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct(StringComparer.Ordinal).ToList()
            : [];

    internal static List<string> AccessRoleIds(EventRegistrationInput registration) =>
        registration is { Enabled: true, Access: EventRegistrationAccess.Roles }
            ? (registration.RoleIds ?? []).Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.Ordinal).ToList()
            : [];

    /// <summary>Required quiz to store: none with registration off.</summary>
    internal static int? RequiredQuizId(EventRegistrationInput registration) => registration.Enabled ? registration.RequiredQuizId : null;

    /// <summary>A problem if the required quiz to store does not exist.</summary>
    internal static async Task<EventProblem?> QuizProblemAsync(ApplicationDbContext db, EventRegistrationInput registration, CancellationToken ct) =>
        RequiredQuizId(registration) is { } quizId && !await db.Quizzes.AnyAsync(q => q.Id == quizId, ct)
            ? new EventProblem(EventProblemCode.QuizNotFound, EventFields.RequiredQuiz)
            : null;

    /// <summary>Minimum and deadline to store: none with registration off or without minimum.</summary>
    internal static (int? Minimum, EventLead? Lead) Minimum(EventRegistrationInput registration) =>
        registration is { Enabled: true, MinimumParticipants: { } minimum } ? (minimum, registration.MinimumLead) : (null, null);

    internal static List<string> CleanChoices(IReadOnlyList<string>? choices) =>
        (choices ?? []).Select(c => c.Trim()).Where(c => c.Length > 0).ToList();

    /// <summary>Copies the settings to <paramref name="ev"/>; with registration off, access, roles, completion roles and questions are cleared.</summary>
    private static void ApplyRegistration(Event ev, EventRegistrationInput registration, List<string> accessRoleIds)
    {
        ev.RegistrationEnabled = registration.Enabled;
        ev.RegistrationAccess = registration.Enabled ? registration.Access : EventRegistrationAccess.AllUsers;
        var (minimum, lead) = Minimum(registration);
        if (minimum != ev.MinimumParticipants || lead != ev.MinimumLead)
        {
            // A new minimum or deadline is checked again at its deadline.
            ev.MinimumCheckedAt = null;
        }

        (ev.MinimumParticipants, ev.MinimumLeadAmount, ev.MinimumLeadUnit) = (minimum, lead?.Amount, lead?.Unit);
        ev.RequiredQuizId = RequiredQuizId(registration);
        var completionRoleIds = CompletionRoleIds(registration);
        ev.CompletionRoles.RemoveAll(r => !completionRoleIds.Contains(r.RoleId));
        foreach (var roleId in completionRoleIds.Where(id => ev.CompletionRoles.All(r => r.RoleId != id)))
        {
            ev.CompletionRoles.Add(new EventCompletionRole { RoleId = roleId });
        }

        ev.RegistrationRoles.RemoveAll(r => !accessRoleIds.Contains(r.RoleId));
        foreach (var roleId in accessRoleIds.Where(id => ev.RegistrationRoles.All(r => r.RoleId != id)))
        {
            ev.RegistrationRoles.Add(new EventRegistrationRole { RoleId = roleId });
        }

        var questions = registration.Enabled ? registration.Questions ?? [] : [];
        // Questions are replaced as a whole; registrations keep their own copy of the labels.
        ev.Questions.Clear();
        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            ev.Questions.Add(new EventQuestion
            {
                Position = i + 1,
                Label = q.Label!.Trim(),
                Type = q.Type,
                Required = q.Required,
                MaxLength = q.Type == BookingAttributeType.Text ? q.MaxLength ?? BookingAttributeDefinition.DefaultMaxLength : BookingAttributeDefinition.DefaultMaxLength,
                Choices = q.Type == BookingAttributeType.Select ? CleanChoices(q.Choices) : [],
                Url = BookingAttributeRules.Clean(q.Url),
            });
        }
    }

    private static async Task<Dictionary<string, string>> RoleNamesAsync(ApplicationDbContext db, CancellationToken ct) =>
        await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name ?? r.Id, ct);

    /// <summary>
    /// A problem per resource whose instances, together with blocked times and bookings of other events, would be exceeded. Ordinary
    /// bookings are not counted; they are conflicts.
    /// </summary>
    private async Task<List<EventProblem>> UnavailableAsync(ApplicationDbContext db, int? id, EventInput input, Dictionary<int, Resource> byId,
        CancellationToken ct)
    {
        var problems = new List<EventProblem>();
        foreach (var (resourceId, instances) in Occupied(input.Resources))
        {
            var resource = byId[resourceId];
            var blocked = await db.BlockedTimes.AsNoTracking().Include(b => b.Resources.Where(x => x.ResourceId == resource.Id))
                .Where(b => (id == null || b.EventId != id) && b.Resources.Any(x => x.ResourceId == resource.Id)
                            && b.Start < input.End && (b.End == null || input.Start < b.End))
                .ToListAsync(ct);
            var used = await db.Bookings.AsNoTracking()
                .Where(b => b.ResourceId == resource.Id && b.EventId != null && b.EventId != id && b.CancelledAt == null && b.Start < input.End && input.Start < b.End)
                .Select(b => new { b.Start, b.End, b.EventId })
                .ToListAsync(ct);
            var others = blocked
                .Select(b => new Occupation(b.Start, b.End ?? DateTime.MaxValue, BlockedTimeConflicts.Blocked(b.Resources.Single().Instances, resource.Instances), b.Id, b.EventId))
                .Concat(used.Select(b => new Occupation(b.Start, b.End, 1, EventId: b.EventId)))
                .ToList();
            var blocking = EventAvailability.Blocking(resource.Instances, BlockedTimeConflicts.Blocked(instances, resource.Instances),
                input.Start, input.End, others);
            if (blocking.Count == 0)
            {
                continue;
            }

            var eventIds = blocking.Select(o => o.EventId).OfType<int>().Distinct().ToList();
            var names = await db.Events.AsNoTracking().Where(e => eventIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => (Name: e.LocalName(), e.Start, e.End), ct);
            var reasons = await BlockedTimeQueries.ReasonsAsync(db, blocked, ct);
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
                    detail = new BookingProblem(BookingProblemCode.UsedByEvent, resource.LocalName(), From: ev.Start, To: ev.End, Reason: ev.Name);
                }
                else
                {
                    var b = blocked.First(x => x.Id == o.BlockedTimeId);
                    detail = new BookingProblem(b.End is null ? BookingProblemCode.BlockedOpenEnd : BookingProblemCode.Blocked, resource.LocalName(),
                        From: b.Start, To: b.End, Reason: reasons[b.Id]);
                }

                problems.Add(new EventProblem(EventProblemCode.Resource, EventFields.Resources, resource.LocalName(), detail));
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
        var before = stored is null ? [] : Occupied(stored.Resources.Select(r => new EventResourceInput(r.ResourceId, r.Mode, r.Instances)));
        foreach (var (resourceId, instances) in Occupied(input.Resources))
        {
            var resource = byId[resourceId];
            var own = ownBlockedTimes.FirstOrDefault(b => b.Resources.Any(x => x.ResourceId == resource.Id))?.Id;
            var conflicting = await blockedTimes.ConflictingAsync(db, own, stored?.Id, resource, input.Start, input.End, instances, ct);
            if (conflicting.Count == 0)
            {
                continue;
            }

            conflicting.ExceptWith(await blockedTimes.ConflictingAsync(db, own, stored?.Id, resource, input.Start, input.End, 0, ct));
            if (stored is not null && before.TryGetValue(resource.Id, out var storedInstances))
            {
                conflicting.ExceptWith(await blockedTimes.ConflictingAsync(db, own, stored.Id, resource, stored.Start, stored.End,
                    storedInstances, ct));
            }

            ids.UnionWith(conflicting);
        }

        return await BlockedTimeService.DescribeAsync(db, ids, ct);
    }

    /// <summary>One blocked time per blocked resource with the event's period and name; others of the event are removed.</summary>
    private void SyncBlockedTimes(ApplicationDbContext db, Event ev, List<BlockedTime> existing, string actorId)
    {
        var blockedResources = ev.Resources.Where(r => r.Mode == EventResourceMode.Block).ToList();
        foreach (var r in blockedResources)
        {
            var blockedTime = existing.FirstOrDefault(b => b.Resources.Any(x => x.ResourceId == r.ResourceId));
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

            (blockedTime.Start, blockedTime.End, blockedTime.Reason) = (ev.Start, ev.End, ev.Name);
            blockedTime.Resources.Single().Instances = r.Instances;
            blockedTime.ChangedAt = clock.UtcNow;
        }

        db.BlockedTimes.RemoveRange(existing.Where(b => !blockedResources.Any(r => b.Resources.Any(x => x.ResourceId == r.ResourceId))));
    }

    private EventChange HistoryEntry(int eventId, string? actorId, EventChangeKind kind, List<EventFieldChange> fields) =>
        new() { EventId = eventId, At = clock.UtcNow, ActorId = actorId, Kind = kind, Fields = fields };

    /// <summary>
    /// Instances an event takes of each resource, used and blocked together; null = all. "All" in one part excludes the other part
    /// (validated before), so a sum never includes "all".
    /// </summary>
    private static Dictionary<int, int?> Occupied(IEnumerable<EventResourceInput> resources) =>
        resources.GroupBy(r => r.ResourceId).ToDictionary(g => g.Key, g => g.Count() == 1 ? g.Single().Instances : g.Sum(r => r.Instances));

    private static async Task<string?> BudgetNameAsync(ApplicationDbContext db, int? budgetId, CancellationToken ct) =>
        budgetId is { } id ? (await BudgetCharges.NamesAsync(db, [id], ct)).GetValueOrDefault(id) : null;

    /// <summary>
    /// Problems of the event's budget (spec budgets, "Events on a budget"): the responsible user may charge it for the start, and the
    /// regular price of the used resources fits the budget without the event's current bookings. A budget kept with the same responsible
    /// user needs only the start in its period and the budget (see <see cref="BudgetRules.CheckKept"/>).
    /// </summary>
    private async Task<List<EventProblem>> BudgetProblemsAsync(ApplicationDbContext db, Event? current, EventInput input, string responsibleId,
        Dictionary<int, Resource> byId, CancellationToken ct)
    {
        if (input.BudgetId is not { } budgetId)
        {
            return [];
        }

        var cost = 0m;
        foreach (var used in input.Resources.Where(r => r.Mode == EventResourceMode.Use))
        {
            var resource = byId[used.ResourceId];
            var rates = PriceCalculator.Rates(resource, []);
            cost += BlockedTimeConflicts.Blocked(used.Instances, resource.Instances) * BookingPrice.For(rates.PerHour, rates.PerDay, input.Start, input.End);
        }

        var problems = await BudgetCharges.ProblemsAsync(db, budgetId, null, false, responsibleId, input.Start, input.End,
            DateOnly.FromDateTime(clock.Now), cost, ct, current?.BudgetId == budgetId && current.ResponsibleUserId == responsibleId ? 0m : null, excludeEventId: current?.Id);
        return problems.Select(p => new EventProblem(EventProblemCode.Budget, EventFields.Budget, Detail: p)).ToList();
    }

    /// <summary>
    /// Budgets <paramref name="responsibleId"/> may charge for an event from <paramref name="start"/> to <paramref name="end"/>, with their remaining amount
    /// without the bookings of event <paramref name="eventId"/>; the event's current budget stays listed.
    /// </summary>
    public async Task<List<PaymentBudget>> GetBudgetChoicesAsync(ClaimsPrincipal actor, string? responsibleId, DateTime start, DateTime end, int? eventId,
        CancellationToken ct = default)
    {
        if (responsibleId is null || !await MayManageAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var available = await BudgetCharges.AvailableAsync(db, responsibleId, BudgetSpan.Of(start, end), DateOnly.FromDateTime(clock.Now), ct);
        var ids = available.Select(a => a.Budget.Id).ToList();
        if (eventId is { } id && await db.Events.AsNoTracking().Where(e => e.Id == id).Select(e => e.BudgetId).FirstOrDefaultAsync(ct) is { } current
            && !ids.Contains(current))
        {
            ids.Add(current);
        }

        var balances = await BudgetCharges.BalancesAsync(db, ids, ct, excludeEventId: eventId);
        var names = await BudgetCharges.NamesAsync(db, ids.Select(i => (int?)i), ct);
        return ids.Select(i => new PaymentBudget(i, names.GetValueOrDefault(i) ?? "", balances.GetValueOrDefault(i)?.Remaining ?? 0m, true))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static Dictionary<int, int> UsedCounts(Event ev) =>
        ev.Resources.Where(r => r.Mode == EventResourceMode.Use)
            .ToDictionary(r => r.ResourceId, r => BlockedTimeConflicts.Blocked(r.Instances, r.Resource!.Instances));

    private async Task<List<EventSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<Event> query, CancellationToken ct)
    {
        var list = await query.Include(e => e.Resources).ThenInclude(r => r.Resource)
            .Include(e => e.RegistrationRoles).Include(e => e.CompletionRoles).Include(e => e.Questions).AsSplitQuery().ToListAsync(ct);
        var ids = list.Select(e => e.Id).ToList();
        var registered = await db.EventRegistrations
            .Where(r => ids.Contains(r.EventId) && r.Status == EventRegistrationStatus.Registered)
            .GroupBy(r => r.EventId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var waiting = await db.EventRegistrations
            .Where(r => ids.Contains(r.EventId) && r.Status == EventRegistrationStatus.Waiting)
            .GroupBy(r => r.EventId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var people = await PeopleAsync(db, list.SelectMany(e => new[] { e.ResponsibleUserId, e.CreatedById }), ct);
        var now = clock.Now;
        var budgetNames = await BudgetCharges.NamesAsync(db, list.Select(e => e.BudgetId), ct);
        return list.Select(e => new EventSummary(e.Id, e.Name, e.Description, e.Start, e.End, e.Places, e.Fee,
                people.GetValueOrDefault(e.ResponsibleUserId ?? ""),
                e.Resources.OrderBy(r => r.Resource!.LocalName(), StringComparer.CurrentCultureIgnoreCase)
                    .Select(r => new EventResourceSummary(r.ResourceId, r.Resource!.LocalName(), r.Mode, r.Instances, r.Resource.Instances)).ToList(),
                e.Status, EventFormat.CancellationReason(e.CancellationReason, e.CancelledAutomatically, localizer),
                people.GetValueOrDefault(e.CreatedById ?? ""), e.ChangedAt,
                e.Status == EventStatus.Scheduled && e.Start <= now && now < e.End, e.End <= now)
            {
                Translations = e.Translations,
                RegistrationEnabled = e.RegistrationEnabled,
                RegistrationAccess = e.RegistrationAccess,
                RegistrationRoleIds = e.RegistrationRoles.Select(r => r.RoleId).Order(StringComparer.Ordinal).ToList(),
                CompletionRoleIds = e.CompletionRoles.Select(r => r.RoleId).Order(StringComparer.Ordinal).ToList(),
                Questions = e.Questions.OrderBy(q => q.Position).ToList(),
                BudgetId = e.BudgetId,
                BudgetName = e.BudgetId is { } budgetId ? budgetNames.GetValueOrDefault(budgetId) : null,
                Registered = registered.GetValueOrDefault(e.Id),
                Waiting = waiting.GetValueOrDefault(e.Id),
                MinimumParticipants = e.MinimumParticipants,
                MinimumLead = e.MinimumLead,
                RequiredQuizId = e.RequiredQuizId,
                CancelledAutomatically = e.CancelledAutomatically,
            })
            .ToList();
    }

    /// <summary>
    /// User name for each responsible line of <paramref name="history"/>: lines hold user ids; entries written before ids were stored
    /// hold the user name. A line that matches no account maps to "" (deleted user, see <see cref="EventHistory.Display"/>).
    /// </summary>
    private static async Task<Dictionary<string, string>> ResponsibleNamesAsync(ApplicationDbContext db, List<EventChange> history,
        CancellationToken ct)
    {
        var lines = history.SelectMany(c => c.Fields).Where(f => f.Field == EventHistory.Responsible)
            .SelectMany(f => f.Before.Concat(f.After)).Distinct().ToList();
        if (lines.Count == 0)
        {
            return [];
        }

        var users = await db.Users.AsNoTracking().Where(u => lines.Contains(u.Id) || lines.Contains(u.UserName!))
            .Select(u => new { u.Id, u.UserName }).ToListAsync(ct);
        return lines.ToDictionary(l => l, l =>
            users.FirstOrDefault(u => u.Id == l)?.UserName ?? users.FirstOrDefault(u => u.UserName == l)?.UserName ?? "");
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
        && await permissions.HasPermissionAsync(userId, Permissions.ManageEvents, ct);

    /// <summary>For the role choices of the event and the event template form.</summary>
    private async Task<bool> MayManageOrTemplatesAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && (await permissions.HasPermissionAsync(userId, Permissions.ManageEvents, ct)
            || await permissions.HasPermissionAsync(userId, Permissions.ManageEventTemplates, ct));

    private static string UserId(ClaimsPrincipal actor) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("The actor has no user id.");
}
