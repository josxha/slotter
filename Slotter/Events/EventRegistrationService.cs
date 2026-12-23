using Slotter.Payments;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Localization;

namespace Slotter.Events;

/// <param name="Field">For <see cref="RegistrationProblemCode.Answer"/>: the question key (see <see cref="EventQuestions.Key"/>).</param>
/// <param name="Detail">For <see cref="RegistrationProblemCode.Answer"/>: the attribute problem.</param>
public sealed record RegistrationProblem(RegistrationProblemCode Code, string Field = "", BookingProblem? Detail = null);

public sealed record RegistrationResult(IReadOnlyList<RegistrationProblem> Problems)
{
    public bool Succeeded => Problems.Count == 0;

    public static readonly RegistrationResult Ok = new([]);

    public static RegistrationResult Fail(RegistrationProblemCode code) => new([new RegistrationProblem(code)]);
}

/// <param name="From">First day; null = today.</param>
/// <param name="To">Last day; null = open end.</param>
public sealed record EventOverviewFilter(DateOnly? From = null, DateOnly? To = null, string? Search = null);

/// <param name="Registration">Status of the current user's registration; null if none.</param>
public sealed record EventOverviewItem(
    int Id,
    string Name,
    DateTime Start,
    DateTime End,
    decimal? Fee,
    int? Places,
    int? FreePlaces,
    EventRegistrationStatus? Registration);

/// <summary>The current user's registration for an event.</summary>
public sealed record OwnRegistration(
    EventRegistrationStatus Status,
    DateTime RegisteredAt,
    decimal? Fee,
    bool SendReminder,
    IReadOnlyList<EventAnswer> Answers,
    string? CancellationReason);

/// <summary>A registration in the participant list.</summary>
public sealed record Participant(
    int RegistrationId,
    BookingPerson? User,
    string? Email,
    DateTime RegisteredAt,
    EventRegistrationStatus Status,
    DateTime? CancelledAt,
    BookingPerson? CancelledBy,
    string? CancellationReason,
    decimal? Fee,
    DateTime? PaidAt,
    DateTime? CompletedAt,
    IReadOnlyList<EventAnswer> Answers);

/// <summary>What the event page shows to the current user.</summary>
/// <param name="RegisterProblem">Null if the user may register now.</param>
/// <param name="Participants">Only for managers; otherwise empty.</param>
public sealed record EventPageInfo(
    int Id,
    string Name,
    string? Description,
    DateTime Start,
    DateTime End,
    decimal? Fee,
    int? Places,
    int? FreePlaces,
    EventStatus Status,
    string? CancellationReason,
    bool HasStarted,
    bool HasEnded,
    bool RegistrationEnabled,
    IReadOnlyList<BookingAttributeDefinition> Questions,
    OwnRegistration? Own,
    RegistrationProblemCode? RegisterProblem,
    bool CanCancelOwn,
    bool CanManage,
    IReadOnlyList<Participant> Participants);

/// <summary>A registration on the bookings page.</summary>
public sealed record MyRegistration(
    int EventId,
    string Name,
    DateTime Start,
    DateTime End,
    EventRegistrationStatus Status,
    string? CancellationReason);

/// <summary>Event questions as booking attribute definitions, so answers are checked and shown like booking attributes.</summary>
public static class EventQuestions
{
    /// <summary><c>q1</c>, <c>q2</c>, … by position.</summary>
    public static string Key(EventQuestion question) => "q" + question.Position.ToString(CultureInfo.InvariantCulture);

    public static BookingAttributeDefinition Definition(EventQuestion question) => new()
    {
        Key = Key(question),
        Label = question.Label,
        Type = question.Type,
        Required = question.Required,
        Url = question.Url,
        MaxLength = question.MaxLength,
        Choices = question.Choices.Select(c => new BookingAttributeChoice { Value = c, Label = c }).ToList(),
    };

    public static List<BookingAttributeDefinition> Definitions(IEnumerable<EventQuestion> questions) =>
        questions.OrderBy(q => q.Position).Select(Definition).ToList();

    /// <summary>Answers to store for checked input: checkboxes always, others only if given.</summary>
    public static List<EventAnswer> Answers(IEnumerable<EventQuestion> questions, IReadOnlyDictionary<string, string?> values) =>
        BookingAttributeRules.Resolve(Definitions(questions), values, CultureInfo.InvariantCulture)
            .Select(v => new EventAnswer(v.Label, v.Type, v.Value)).ToList();
}

/// <summary>
/// Registrations of signed-in users for events. Registering runs under the database write lock (<see cref="Slotter.Data.WriteLock"/>), so the count
/// of registrations and the insert cannot interleave with another registration or an event change. Rules: <see cref="EventRegistrationRules"/>.
/// </summary>
public sealed class EventRegistrationService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    RegistrationEmailSender emails,
    LocalClock clock,
    IEventRecorder events)
{
    public const int SearchMaxLength = 100;

    /// <summary>Scheduled events that have not ended and that the user may view without "manage events", sorted by start.</summary>
    public async Task<List<EventOverviewItem>> GetOverviewAsync(ClaimsPrincipal actor, EventOverviewFilter filter, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await UserStateAsync(db, userId, null, ct) with { CanManageEvents = false };
        var now = clock.Now;
        var from = (filter.From ?? DateOnly.FromDateTime(now)).ToDateTime(TimeOnly.MinValue);
        var query = db.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Scheduled && e.End > now && e.End > from
                        && (e.RegistrationEnabled || db.EventRegistrations.Any(r => r.EventId == e.Id && r.UserId == userId)));
        if (filter.To is { } to)
        {
            var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(e => e.Start < end);
        }

        var list = await query.Include(e => e.RegistrationRoles).OrderBy(e => e.Start).ThenBy(e => e.Id).ToListAsync(ct);
        if (BookingAttributeRules.Clean(filter.Search) is { } search)
        {
            list = list.Where(e => e.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                                   || (e.Description?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)).ToList();
        }

        var ids = list.Select(e => e.Id).ToList();
        var counts = await ActiveCountsAsync(db, ids, ct);
        var own = await db.EventRegistrations.AsNoTracking().Where(r => r.UserId == userId && ids.Contains(r.EventId))
            .ToDictionaryAsync(r => r.EventId, r => r.Status, ct);
        return list
            .Where(e => EventRegistrationRules.CanView(State(e, counts.GetValueOrDefault(e.Id)),
                user with { Registration = own.TryGetValue(e.Id, out var s) ? s : null }))
            .Select(e => new EventOverviewItem(e.Id, e.Name, e.Start, e.End, e.Fee, e.Places,
                EventRegistrationRules.FreePlaces(e.Places, counts.GetValueOrDefault(e.Id)), own.TryGetValue(e.Id, out var s) ? s : null))
            .ToList();
    }

    /// <summary>
    /// Scheduled events <paramref name="actor"/> is responsible for that have not ended and start before <paramref name="until"/>, by start;
    /// <see cref="EventOverviewItem.Registration"/> is the user's own registration status; free places only with registration on.
    /// </summary>
    public async Task<List<EventOverviewItem>> GetResponsibleAsync(ClaimsPrincipal actor, DateTime until, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return [];
        }

        var now = clock.Now;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Scheduled && e.ResponsibleUserId == userId && e.End > now && e.Start < until)
            .OrderBy(e => e.Start).ThenBy(e => e.Id).ToListAsync(ct);
        var ids = list.Select(e => e.Id).ToList();
        var counts = await ActiveCountsAsync(db, ids, ct);
        var own = await db.EventRegistrations.AsNoTracking().Where(r => r.UserId == userId && ids.Contains(r.EventId))
            .ToDictionaryAsync(r => r.EventId, r => r.Status, ct);
        return list.Select(e => new EventOverviewItem(e.Id, e.Name, e.Start, e.End, e.Fee, e.Places,
            e.RegistrationEnabled ? EventRegistrationRules.FreePlaces(e.Places, counts.GetValueOrDefault(e.Id)) : null,
            own.TryGetValue(e.Id, out var s) ? s : null)).ToList();
    }

    /// <summary>
    /// Scheduled events open to all signed-in users with registration on that start after now and before <paramref name="until"/>, by
    /// start; shown to visitors who are not signed in.
    /// </summary>
    public async Task<List<EventOverviewItem>> GetPublicUpcomingAsync(DateTime until, CancellationToken ct = default)
    {
        var now = clock.Now;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Scheduled && e.RegistrationEnabled && e.RegistrationAccess == EventRegistrationAccess.AllUsers
                        && e.Start > now && e.Start < until)
            .OrderBy(e => e.Start).ThenBy(e => e.Id).ToListAsync(ct);
        var counts = await ActiveCountsAsync(db, list.Select(e => e.Id).ToList(), ct);
        return list.Select(e => new EventOverviewItem(e.Id, e.Name, e.Start, e.End, e.Fee, e.Places,
            EventRegistrationRules.FreePlaces(e.Places, counts.GetValueOrDefault(e.Id)), null)).ToList();
    }

    /// <summary>The event page for the current user; null if the event does not exist or the user may not view it.</summary>
    public async Task<EventPageInfo?> GetPageAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var ev = await db.Events.AsNoTracking().Include(e => e.RegistrationRoles).Include(e => e.Questions).AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev is null)
        {
            return null;
        }

        var own = await db.EventRegistrations.AsNoTracking().FirstOrDefaultAsync(r => r.EventId == id && r.UserId == userId, ct);
        var user = await UserStateAsync(db, userId, own?.Status, ct) with { IsResponsible = ev.ResponsibleUserId == userId };
        var active = (await ActiveCountsAsync(db, [id], ct)).GetValueOrDefault(id);
        var state = State(ev, active);
        if (!EventRegistrationRules.CanView(state, user))
        {
            return null;
        }

        var now = clock.Now;
        var participants = user.CanManageEvents ? await ParticipantsAsync(db, id, ct) : [];
        return new EventPageInfo(ev.Id, ev.Name, ev.Description, ev.Start, ev.End, ev.Fee, ev.Places,
            EventRegistrationRules.FreePlaces(ev.Places, active), ev.Status, ev.CancellationReason, ev.Start <= now, ev.End <= now,
            ev.RegistrationEnabled, EventQuestions.Definitions(ev.Questions),
            own is null ? null : new OwnRegistration(own.Status, own.RegisteredAt, own.Fee, own.SendReminder, own.Answers, own.CancellationReason),
            EventRegistrationRules.RegisterProblem(state, user, now),
            EventRegistrationRules.CancelOwnProblem(state, own?.Status, now) is null,
            user.CanManageEvents, participants);
    }

    /// <summary>True if the user may open the event page (see <see cref="EventRegistrationRules.CanView"/>), for links.</summary>
    public async Task<IReadOnlySet<int>> ViewableAsync(string userId, IReadOnlyCollection<int> eventIds, CancellationToken ct = default)
    {
        if (eventIds.Count == 0)
        {
            return new HashSet<int>();
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await UserStateAsync(db, userId, null, ct);
        if (user.CanManageEvents)
        {
            return eventIds.ToHashSet();
        }

        var list = await db.Events.AsNoTracking().Include(e => e.RegistrationRoles).Where(e => eventIds.Contains(e.Id)).ToListAsync(ct);
        var own = await db.EventRegistrations.AsNoTracking().Where(r => r.UserId == userId && eventIds.Contains(r.EventId))
            .ToDictionaryAsync(r => r.EventId, r => r.Status, ct);
        return list.Where(e => EventRegistrationRules.CanView(State(e, 0),
                user with { Registration = own.TryGetValue(e.Id, out var s) ? s : null, IsResponsible = e.ResponsibleUserId == userId }))
            .Select(e => e.Id).ToHashSet();
    }

    /// <summary>
    /// Registers the current user. <paramref name="answers"/> maps question keys to raw values. Re-registering after a cancellation
    /// reuses the registration and replaces answers, fee, language and marks.
    /// </summary>
    public async Task<RegistrationResult> RegisterAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?> answers,
        bool sendReminder, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        var culture = CultureInfo.CurrentUICulture.Name;
        Event ev;
        EventRegistration registration;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Events.Include(e => e.RegistrationRoles).Include(e => e.Questions).AsSplitQuery()
                .FirstOrDefaultAsync(e => e.Id == id, ct);
            if (loaded is null)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            var existing = await db.EventRegistrations.FirstOrDefaultAsync(r => r.EventId == id && r.UserId == userId, ct);
            var user = await UserStateAsync(db, userId, existing?.Status, ct) with { IsResponsible = loaded.ResponsibleUserId == userId };
            var state = State(loaded, (await ActiveCountsAsync(db, [id], ct)).GetValueOrDefault(id));
            if (!EventRegistrationRules.CanView(state, user))
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            if (EventRegistrationRules.RegisterProblem(state, user, clock.Now) is { } problem)
            {
                return RegistrationResult.Fail(problem);
            }

            var definitions = EventQuestions.Definitions(loaded.Questions);
            var answerProblems = BookingAttributeRules.Check(definitions, answers);
            if (answerProblems.Count > 0)
            {
                return new RegistrationResult(answerProblems
                    .Select(p => new RegistrationProblem(RegistrationProblemCode.Answer, p.Field ?? "", p)).ToList());
            }

            registration = existing ?? new EventRegistration { EventId = id, UserId = userId };
            registration.RegisteredAt = clock.UtcNow;
            registration.ScheduledAt = clock.Now;
            registration.Status = EventRegistrationStatus.Registered;
            registration.CancelledAt = null;
            registration.CancelledById = null;
            registration.CancellationReason = null;
            registration.Fee = loaded.Fee;
            registration.Culture = LocalizationExtensions.SupportedCultures.Contains(culture) ? culture : LocalizationExtensions.DefaultCulture;
            registration.SendReminder = sendReminder;
            registration.ReminderSentAt = null;
            registration.CompletedAt = null;
            registration.CompletedById = null;
            registration.Answers = EventQuestions.Answers(loaded.Questions, answers);
            if (existing is null)
            {
                db.EventRegistrations.Add(registration);
            }
            else if ((await PaymentQueries.LatestOfRegistrationAsync(db, existing.Id, ct))?.Status == PaymentStatus.Paid)
            {
                // A new registration starts unpaid; the old payment stays in the record.
                db.Payments.Add(new Payment { EventRegistrationId = existing.Id, Status = PaymentStatus.NotPaid, At = clock.UtcNow, ById = userId });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            ev = loaded;
        }

        await RecordAsync(actor, EventTypes.Resources.RegistrationCreated, ev, registration.UserId, null, ct);
        await emails.SendRegisteredAsync(ev, registration, ct);
        return RegistrationResult.Ok;
    }

    /// <summary>Cancels the current user's registration before the start; the place becomes free.</summary>
    public async Task<RegistrationResult> CancelOwnAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        Event ev;
        EventRegistration registration;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.EventRegistrations.Include(r => r.Event).FirstOrDefaultAsync(r => r.EventId == id && r.UserId == userId, ct);
            if (loaded is null)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotRegistered);
            }

            if (EventRegistrationRules.CancelOwnProblem(State(loaded.Event!, 0), loaded.Status, clock.Now) is { } problem)
            {
                return RegistrationResult.Fail(problem);
            }

            Cancel(loaded, userId, null);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            (ev, registration) = (loaded.Event!, loaded);
        }

        await RecordAsync(actor, EventTypes.Resources.RegistrationCancelled, ev, registration.UserId, null, ct);
        await emails.SendOwnCancellationAsync(ev, registration, ct);
        return RegistrationResult.Ok;
    }

    /// <summary>Removes a registered participant before the end of the event ("manage events").</summary>
    public async Task<RegistrationResult> RemoveAsync(ClaimsPrincipal actor, int registrationId, string? reason, CancellationToken ct = default)
    {
        var text = BookingAttributeRules.Clean(reason);
        if (text?.Length > EventRegistration.ReasonMaxLength)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.ReasonTooLong);
        }

        return await ManageAsync(actor, registrationId, EventTypes.Resources.RegistrationCancelled, (registration, actorId) =>
        {
            if (EventRegistrationRules.RemoveProblem(State(registration.Event!, 0), registration.Status, clock.Now) is { } problem)
            {
                return problem;
            }

            Cancel(registration, actorId, text);
            return null;
        }, (registration, _) => emails.SendRemovedAsync(registration.Event!, registration, ct), text, ct);
    }

    /// <summary>Sets or removes the payment mark of a registration with a fee above 0 ("manage events").</summary>
    public Task<RegistrationResult> SetPaidAsync(ClaimsPrincipal actor, int registrationId, bool paid, CancellationToken ct = default) =>
        ManageAsync(actor, registrationId, null, (registration, actorId) =>
        {
            return registration.Fee is > 0 ? null : RegistrationProblemCode.NoFee;
        }, null, null, ct, async (db, registration, actorId) =>
        {
            var status = paid ? PaymentStatus.Paid : PaymentStatus.NotPaid;
            if (((await PaymentQueries.LatestOfRegistrationAsync(db, registration.Id, ct))?.Status ?? PaymentStatus.NotPaid) != status)
            {
                db.Payments.Add(new Payment { EventRegistrationId = registration.Id, Status = status, At = clock.UtcNow, ById = actorId });
            }

            return null;
        });

    /// <summary>
    /// Sets or removes the completion mark after the start ("manage events"). Setting it adds the event's completion role unless the
    /// participant holds it; removing it keeps the role.
    /// </summary>
    public async Task<RegistrationResult> SetCompletedAsync(ClaimsPrincipal actor, int registrationId, bool completed, CancellationToken ct = default)
    {
        string? addedRole = null;
        var result = await ManageAsync(actor, registrationId, completed ? EventTypes.Resources.ParticipantCompleted : null,
            (registration, actorId) =>
            {
                if (EventRegistrationRules.CompleteProblem(State(registration.Event!, 0), registration.Status, clock.Now) is { } problem)
                {
                    return problem;
                }

                (registration.CompletedAt, registration.CompletedById) = completed ? ((DateTime?)clock.UtcNow, (string?)actorId) : (null, null);
                return null;
            },
            null, null, ct, async (db, registration, actorId) =>
            {
                // Anonymized registrations (deleted account) have nobody to give the role to. Built-in roles are never granted on
                // completion (saving rejects them); an older or restored event that names one adds nothing.
                if (!completed || registration.Event!.CompletionRoleId is not { } roleId || BuiltInRoles.IsBuiltIn(roleId)
                    || registration.UserId is not { } participantId
                    || await db.UserRoles.AnyAsync(ur => ur.RoleId == roleId && ur.UserId == participantId, ct))
                {
                    return null;
                }

                // Adding the role is adding a member: the actor must hold every current permission of the role, as in RoleService.
                var rolePermissions = RoleRules.FilterPermissions(await db.RoleClaims
                    .Where(c => c.RoleId == roleId && c.ClaimType == Permissions.ClaimType).Select(c => c.ClaimValue).ToListAsync(ct));
                if (!RoleRules.CanPassOn(await permissions.GetPermissionsAsync(actorId, ct), rolePermissions))
                {
                    return RegistrationProblemCode.CompletionRoleMissingPermissions;
                }

                db.UserRoles.Add(new IdentityUserRole<string> { RoleId = roleId, UserId = participantId });
                addedRole = await db.Roles.Where(r => r.Id == roleId).Select(r => r.Name).FirstOrDefaultAsync(ct) ?? roleId;
                return null;
            });
        if (result.Succeeded && addedRole is not null)
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var registration = await db.EventRegistrations.AsNoTracking().FirstAsync(r => r.Id == registrationId, ct);
            var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == registration.UserId, ct);
            await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Roles, EventTypes.Roles.MemberAdded,
                EventActor.From(actor), EventSubject.User(user), new Dictionary<string, string> { [EventDetailKeys.Role] = addedRole }), ct);
        }

        return result;
    }

    /// <summary>The current user's registrations of events that have not ended, sorted by start.</summary>
    public async Task<List<MyRegistration>> GetMineAsync(ClaimsPrincipal actor, bool showCancelled, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return [];
        }

        var now = clock.Now;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.EventRegistrations.AsNoTracking()
            .Where(r => r.UserId == userId && r.Event!.End > now && (showCancelled || r.Status == EventRegistrationStatus.Registered))
            .OrderBy(r => r.Event!.Start).ThenBy(r => r.EventId)
            .Select(r => new MyRegistration(r.EventId, r.Event!.Name, r.Event.Start, r.Event.End, r.Status,
                r.CancellationReason ?? (r.Event.Status == EventStatus.Cancelled ? r.Event.CancellationReason : null)))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Called by the event change inside its transaction when the period changes: a new start schedules the reminders again. Returns the
    /// registered participants for the "event moved" emails.
    /// </summary>
    public async Task<List<EventRegistration>> RescheduleAsync(ApplicationDbContext db, int eventId, bool startChanged, CancellationToken ct)
    {
        var list = await db.EventRegistrations.Where(r => r.EventId == eventId && r.Status == EventRegistrationStatus.Registered).ToListAsync(ct);
        if (startChanged)
        {
            foreach (var r in list)
            {
                (r.ScheduledAt, r.ReminderSentAt) = (clock.Now, null);
            }
        }

        return list;
    }

    /// <summary>Called by the event cancellation inside its transaction: cancels all registrations and returns them for the emails.</summary>
    public async Task<List<EventRegistration>> CancelAllAsync(ApplicationDbContext db, int eventId, string actorId, string reason,
        CancellationToken ct)
    {
        var list = await db.EventRegistrations.Where(r => r.EventId == eventId && r.Status == EventRegistrationStatus.Registered).ToListAsync(ct);
        foreach (var r in list)
        {
            Cancel(r, actorId, reason);
        }

        return list;
    }

    private void Cancel(EventRegistration registration, string actorId, string? reason)
    {
        registration.Status = EventRegistrationStatus.Cancelled;
        registration.CancelledAt = clock.UtcNow;
        registration.CancelledById = actorId;
        registration.CancellationReason = reason;
    }

    /// <summary>
    /// Loads a registration with its event for a manager, applies <paramref name="change"/> (returns a problem or null), runs
    /// <paramref name="extra"/> in the same transaction, saves, then logs <paramref name="logType"/> and runs <paramref name="after"/>.
    /// </summary>
    private async Task<RegistrationResult> ManageAsync(ClaimsPrincipal actor, int registrationId, string? logType,
        Func<EventRegistration, string, RegistrationProblemCode?> change, Func<EventRegistration, string, Task>? after, string? reason,
        CancellationToken ct, Func<ApplicationDbContext, EventRegistration, string, Task<RegistrationProblemCode?>>? extra = null)
    {
        if (UserIdOf(actor) is not { } actorId || !await permissions.HasPermissionAsync(actorId, Permissions.ManageEvents, ct))
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        EventRegistration registration;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.EventRegistrations.Include(r => r.Event).FirstOrDefaultAsync(r => r.Id == registrationId, ct);
            if (loaded is null)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            if (change(loaded, actorId) is { } problem)
            {
                return RegistrationResult.Fail(problem);
            }

            if (extra is not null && await extra(db, loaded, actorId) is { } extraProblem)
            {
                return RegistrationResult.Fail(extraProblem);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            registration = loaded;
        }

        if (logType is not null)
        {
            await RecordAsync(actor, logType, registration.Event!, registration.UserId, reason, ct);
        }

        if (after is not null)
        {
            await after(registration, actorId);
        }

        return RegistrationResult.Ok;
    }

    /// <param name="participantId">Null for an anonymized registration; the event then names no participant.</param>
    private async Task RecordAsync(ClaimsPrincipal actor, string type, Event ev, string? participantId, string? reason, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var participant = participantId is null
            ? ""
            : await db.Users.Where(u => u.Id == participantId).Select(u => u.UserName).FirstOrDefaultAsync(ct) ?? participantId;
        var details = new Dictionary<string, string>
        {
            [EventDetailKeys.UserName] = participant,
            [EventDetailKeys.Interval] = BlockedTimeFormat.InvariantPeriod(ev.Start, ev.End),
        };
        if (participantId is not null)
        {
            details[EventDetailKeys.UserId] = participantId;
        }
        if (reason is not null)
        {
            details[EventDetailKeys.CancellationReason] = reason;
        }

        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Event, ev.Id.ToString(CultureInfo.InvariantCulture), ev.Name), details), ct);
    }

    private static async Task<List<Participant>> ParticipantsAsync(ApplicationDbContext db, int eventId, CancellationToken ct)
    {
        var list = await db.EventRegistrations.AsNoTracking().Where(r => r.EventId == eventId).OrderBy(r => r.RegisteredAt).ToListAsync(ct);
        var paid = await PaymentQueries.PaidRegistrationsAsync(db, list.Select(r => r.Id).ToList(), ct);
        var ids = list.SelectMany(r => new[] { r.UserId, r.CancelledById }).OfType<string>().Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (Person: new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), u.Email), ct);
        return list.Select(r =>
            {
                var u = r.UserId is { } userId && users.TryGetValue(userId, out var found) ? found : default;
                return new Participant(r.Id, u.Person, u.Email, r.RegisteredAt,
                    r.Status, r.CancelledAt, r.CancelledById is { } c && users.TryGetValue(c, out var cu) ? cu.Person : null,
                    r.CancellationReason, r.Fee, paid.TryGetValue(r.Id, out var paidAt) ? paidAt : null, r.CompletedAt, r.Answers);
            })
            .ToList();
    }

    private static async Task<Dictionary<int, int>> ActiveCountsAsync(ApplicationDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct) =>
        await db.EventRegistrations
            .Where(r => ids.Contains(r.EventId) && r.Status == EventRegistrationStatus.Registered)
            .GroupBy(r => r.EventId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    private async Task<RegistrationUserState> UserStateAsync(ApplicationDbContext db, string userId, EventRegistrationStatus? registration,
        CancellationToken ct)
    {
        var roleIds = await db.RoleIdsOfAsync(userId, ct);
        var isAdmin = roleIds.Any(BuiltInRoles.HoldsAllPermissions);
        var canManage = isAdmin || await permissions.HasPermissionAsync(userId, Permissions.ManageEvents, ct);
        return new RegistrationUserState(roleIds, isAdmin, canManage, registration);
    }

    private static RegistrationEventState State(Event ev, int active) =>
        new(ev.Status, ev.Start, ev.End, ev.RegistrationEnabled, ev.RegistrationAccess,
            ev.RegistrationRoles.Select(r => r.RoleId).ToHashSet(), ev.Places, active);

    private static string? UserIdOf(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier);
}
