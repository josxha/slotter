using Slotter.Payments;
using Slotter.Wallets;
using Slotter.Budgets;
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

/// <summary>
/// Payment chosen when registering: a budget and the purpose; null budget = manual payment, optionally with the wallet balance first.
/// </summary>
public sealed record RegistrationCharge(int? BudgetId, string? Purpose, bool UseWallet = false);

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
    EventRegistrationStatus? Registration)
{
    /// <summary>Position of the current user on the waiting list; null if not waiting.</summary>
    public int? Position { get; init; }
}

/// <summary>The current user's registration for an event.</summary>
public sealed record OwnRegistration(
    EventRegistrationStatus Status,
    DateTime RegisteredAt,
    decimal? Fee,
    bool SendReminder,
    IReadOnlyList<EventAnswer> Answers,
    string? CancellationReason)
{
    /// <summary>Name of the budget the fee is charged to or reserved on; null if the user pays themselves.</summary>
    public string? Budget { get; init; }

    public string? Purpose { get; init; }

    /// <summary>Payment state of the fee; <see cref="PaymentState.None"/> without fee.</summary>
    public PaymentState Payment { get; init; } = PaymentState.None;

    /// <summary>Refunded to the wallet.</summary>
    public decimal Refunded { get; init; }
}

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
    IReadOnlyList<EventAnswer> Answers)
{
    /// <summary>Name of the budget the fee is charged to ("paid via") or reserved on; null if not charged.</summary>
    public string? Budget { get; init; }

    public string? Purpose { get; init; }

    /// <summary>Payment state of the fee; <see cref="PaymentState.None"/> without fee.</summary>
    public PaymentState Payment { get; init; } = PaymentState.None;

    /// <summary>Payment details of the manual payment.</summary>
    public string? PaymentDetails { get; init; }

    /// <summary>Refunded to the wallet.</summary>
    public decimal Refunded { get; init; }
}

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
    IReadOnlyList<Participant> Participants)
{
    /// <summary>Users on the waiting list.</summary>
    public int Waiting { get; init; }

    /// <summary>Position of the current user on the waiting list; null if not waiting.</summary>
    public int? Position { get; init; }

    /// <summary>Null if the user may join the waiting list now.</summary>
    public RegistrationProblemCode? JoinProblem { get; init; }

    public bool CanLeaveWaitingList { get; init; }

    /// <summary>Minimum number of participants, only while the event is scheduled and its deadline has not passed; otherwise null.</summary>
    public int? MinimumParticipants { get; init; }

    /// <summary>Time after which the event is cancelled with fewer participants than <see cref="MinimumParticipants"/>.</summary>
    public DateTime? MinimumDeadline { get; init; }

    /// <summary>Wallet balance of the current user, for "Use wallet balance" and "Pay from wallet".</summary>
    public decimal WalletBalance { get; init; }

    /// <summary>The current user holds "Manage wallets" ("Refund to wallet" in the participant list).</summary>
    public bool CanManageWallets { get; init; }

    /// <summary>The quiz the event requires with the current user's pass; null if none.</summary>
    public Quizzes.QuizRequirement? RequiredQuiz { get; init; }
}

/// <summary>A registration on the bookings page.</summary>
public sealed record MyRegistration(
    int EventId,
    string Name,
    DateTime Start,
    DateTime End,
    EventRegistrationStatus Status,
    string? CancellationReason)
{
    /// <summary>Position on the waiting list; null if not waiting.</summary>
    public int? Position { get; init; }

    /// <summary>A waiting-list entry ended because registration closed (not left or removed).</summary>
    public bool RegistrationClosed { get; init; }
}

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
    IEventRecorder events,
    Microsoft.Extensions.Localization.IStringLocalizer<Resources.AppStrings> localizer)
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
            list = list.Where(e => e.LocalName().Contains(search, StringComparison.CurrentCultureIgnoreCase)
                                   || (e.LocalDescription()?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)).ToList();
        }

        var ids = list.Select(e => e.Id).ToList();
        var counts = await ActiveCountsAsync(db, ids, ct);
        var own = await db.EventRegistrations.AsNoTracking().Where(r => r.UserId == userId && ids.Contains(r.EventId))
            .ToDictionaryAsync(r => r.EventId, r => r.Status, ct);
        var positions = await PositionsAsync(db, userId, ids, ct);
        return list
            .Where(e => EventRegistrationRules.CanView(State(e, counts.GetValueOrDefault(e.Id)),
                user with { Registration = own.TryGetValue(e.Id, out var s) ? s : null }))
            .Select(e => new EventOverviewItem(e.Id, e.LocalName(), e.Start, e.End, e.Fee, e.Places,
                EventRegistrationRules.FreePlaces(e.Places, counts.GetValueOrDefault(e.Id)), own.TryGetValue(e.Id, out var s) ? s : null)
            {
                Position = positions.TryGetValue(e.Id, out var position) ? position : null,
            })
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
        return list.Select(e => new EventOverviewItem(e.Id, e.LocalName(), e.Start, e.End, e.Fee, e.Places,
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
        return list.Select(e => new EventOverviewItem(e.Id, e.LocalName(), e.Start, e.End, e.Fee, e.Places,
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
        var automaticReason = ev.CancelledAutomatically ? EventFormat.CancellationReason(null, true, localizer) : null;
        var quiz = ev.RequiredQuizId is { } quizId ? await Quizzes.QuizService.RequirementAsync(db, quizId, userId, clock.UtcNow, ct) : null;
        // Without a valid pass the page offers the quiz where it would offer to register or to join the waiting list.
        RegistrationProblemCode? QuizGate(RegistrationProblemCode? problem) =>
            problem is null && quiz is { Pass: null } ? RegistrationProblemCode.QuizNotPassed : problem;
        var participants = user.CanManageEvents ? await ParticipantsAsync(db, ev, automaticReason, ct) : [];
        var waiting = await db.EventRegistrations.CountAsync(r => r.EventId == id && r.Status == EventRegistrationStatus.Waiting, ct);
        // Shown until the deadline; afterwards the event is either cancelled or takes place.
        var minimumShown = ev is { Status: EventStatus.Scheduled, MinimumParticipants: not null, MinimumLead: { } lead }
            && EventMinimum.DeadlineUtc(ev.Start, lead, clock.Zone) > clock.UtcNow;
        return new EventPageInfo(ev.Id, ev.LocalName(), ev.LocalDescription(), ev.Start, ev.End, ev.Fee, ev.Places,
            EventRegistrationRules.FreePlaces(ev.Places, active), ev.Status,
            EventFormat.CancellationReason(ev.CancellationReason, ev.CancelledAutomatically, localizer), ev.Start <= now, ev.End <= now,
            ev.RegistrationEnabled, EventQuestions.Definitions(ev.Questions),
            own is null ? null : new OwnRegistration(own.Status, own.RegisteredAt, own.Fee, own.SendReminder, own.Answers,
                own.CancellationReason ?? (EndedByAutomaticCancellation(ev, own) ? automaticReason : null))
            {
                Budget = own.BudgetId is { } budgetId ? (await BudgetCharges.NamesAsync(db, [budgetId], ct)).GetValueOrDefault(budgetId) : null,
                Purpose = own.BudgetPurpose,
                Payment = own.Fee is > 0 ? await PaymentLedger.StateAsync(db, PaymentSubject.Registration(own.Id), own.Fee.Value, ct) : PaymentState.None,
                Refunded = await RefundedAsync(db, own, ct),
            },
            QuizGate(EventRegistrationRules.RegisterProblem(state, user, now)),
            EventRegistrationRules.CancelOwnProblem(state, own?.Status, now) is null,
            user.CanManageEvents, participants)
        {
            Waiting = waiting,
            Position = (await PositionsAsync(db, userId, [id], ct)).TryGetValue(id, out var position) ? position : null,
            JoinProblem = QuizGate(EventRegistrationRules.JoinWaitingListProblem(state, user, now)),
            CanLeaveWaitingList = EventRegistrationRules.LeaveWaitingListProblem(state, own?.Status, now) is null,
            MinimumParticipants = minimumShown ? ev.MinimumParticipants : null,
            MinimumDeadline = minimumShown ? EventMinimum.Deadline(ev.Start, ev.MinimumLead!, clock.Zone) : null,
            WalletBalance = await WalletLedger.BalanceAsync(db, userId, ct),
            CanManageWallets = await permissions.HasPermissionAsync(userId, Permissions.ManageWallets, ct),
            RequiredQuiz = quiz,
        };
    }

    /// <summary>Refunds of the current registration; registering again reuses the row, so earlier refunds are left out.</summary>
    private static Task<decimal> RefundedAsync(ApplicationDbContext db, EventRegistration registration, CancellationToken ct) =>
        db.WalletTransactions.Where(t => t.EventRegistrationId == registration.Id && t.Kind == WalletTransactionKind.Refund
                                         && t.At >= registration.RegisteredAt).SumAsync(t => t.Amount, ct);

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
    public Task<RegistrationResult> RegisterAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?> answers,
        bool sendReminder, RegistrationCharge? charge = null, CancellationToken ct = default) =>
        EnterAsync(actor, id, answers, sendReminder, charge, waitingList: false, ct);

    /// <summary>
    /// Puts the current user on the waiting list of a full event. Stores the same data as a registration; a promotion keeps it. Joining
    /// again after leaving reuses the row and puts the user at the end.
    /// </summary>
    public Task<RegistrationResult> JoinWaitingListAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?> answers,
        bool sendReminder, RegistrationCharge? charge = null, CancellationToken ct = default) =>
        EnterAsync(actor, id, answers, sendReminder, charge, waitingList: true, ct);

    /// <summary>Budgets the current user may choose as payment for event <paramref name="id"/>; empty if the event has no fee.</summary>
    public async Task<List<PaymentBudget>> GetPaymentBudgetsAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var ev = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev?.Fee is not > 0)
        {
            return [];
        }

        var available = await BudgetCharges.AvailableAsync(db, userId, BudgetSpan.Of(ev.Start, ev.End), DateOnly.FromDateTime(clock.Now), ct);
        return available.Select(a => new PaymentBudget(a.Budget.Id, a.Budget.Name, a.Balance.Remaining,
            BudgetRules.Fits(a.Budget, a.Balance, ev.Fee.Value), a.Budget.PurposeMode)).ToList();
    }

    private async Task<RegistrationResult> EnterAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?> answers,
        bool sendReminder, RegistrationCharge? charge, bool waitingList, CancellationToken ct)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        var culture = CultureInfo.CurrentUICulture.Name;
        Event ev;
        EventRegistration registration;
        var position = 0;
        WalletMove? walletMove = null;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Events.Include(e => e.RegistrationRoles).Include(e => e.Questions).AsSplitQuery()
                .FirstOrDefaultAsync(e => e.Id == id, ct);
            if (loaded is null)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            // A place freed outside a user operation (e.g. a deleted account) goes to the waiting list first, not to the next to register.
            var promoted = await PromoteAsync(db, id, ct);
            if (promoted.Count > 0)
            {
                await tx.CommitAsync(ct);
                await NotifyPromotedAsync(null, promoted, ct);
                return await EnterAsync(actor, id, answers, sendReminder, charge, waitingList, ct);
            }

            var existing = await db.EventRegistrations.FirstOrDefaultAsync(r => r.EventId == id && r.UserId == userId, ct);
            var user = await UserStateAsync(db, userId, existing?.Status, ct) with { IsResponsible = loaded.ResponsibleUserId == userId };
            var state = State(loaded, (await ActiveCountsAsync(db, [id], ct)).GetValueOrDefault(id));
            if (!EventRegistrationRules.CanView(state, user))
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            var problem = waitingList
                ? EventRegistrationRules.JoinWaitingListProblem(state, user, clock.Now)
                : EventRegistrationRules.RegisterProblem(state, user, clock.Now);
            if (problem is { } code)
            {
                return RegistrationResult.Fail(code);
            }

            if (loaded.RequiredQuizId is { } quizId
                && await Quizzes.QuizService.RequirementAsync(db, quizId, userId, clock.UtcNow, ct) is { Pass: null })
            {
                return RegistrationResult.Fail(RegistrationProblemCode.QuizNotPassed);
            }

            var definitions = EventQuestions.Definitions(loaded.Questions);
            var answerProblems = BookingAttributeRules.Check(definitions, answers);
            if (answerProblems.Count > 0)
            {
                return new RegistrationResult(answerProblems
                    .Select(p => new RegistrationProblem(RegistrationProblemCode.Answer, p.Field ?? "", p)).ToList());
            }

            var chargeProblems = await ChargeProblemsAsync(db, loaded, userId, charge, existing?.Id, ct);
            var useWallet = charge is { UseWallet: true, BudgetId: null } && loaded.Fee is > 0;
            if (useWallet && await WalletProblemAsync(db, userId, ct) is { } walletProblem)
            {
                chargeProblems.Add(walletProblem);
            }

            if (chargeProblems.Count > 0)
            {
                return new RegistrationResult(chargeProblems);
            }

            registration = existing ?? new EventRegistration { EventId = id, UserId = userId };
            registration.RegisteredAt = clock.UtcNow;
            registration.ScheduledAt = clock.Now;
            registration.Status = waitingList ? EventRegistrationStatus.Waiting : EventRegistrationStatus.Registered;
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
            registration.BudgetId = charge?.BudgetId;
            registration.BudgetPurpose = await BudgetCharges.StoredPurposeAsync(db, charge?.BudgetId, charge?.Purpose, ct);
            if (existing is null)
            {
                db.EventRegistrations.Add(registration);
            }
            else if (await PaymentQueries.LatestOfRegistrationAsync(db, existing.Id, ct) is { } old
                     && (old.Status == PaymentStatus.Paid || old.ManualAmount > 0))
            {
                // A new registration starts unpaid; the old payment stays in the record.
                db.Payments.Add(new Payment
                {
                    EventRegistrationId = existing.Id, Status = PaymentStatus.NotPaid, At = clock.UtcNow, ById = userId, ManualAmount = 0m,
                });
            }

            await db.SaveChangesAsync(ct);
            if (!waitingList && registration.BudgetId is { } budgetId)
            {
                db.Payments.Add(new Payment { EventRegistrationId = registration.Id, Status = PaymentStatus.Paid, At = clock.UtcNow, ById = userId,
                    BudgetId = budgetId });
                await db.SaveChangesAsync(ct);
            }
            if (useWallet)
            {
                walletMove = await PayAsync(db, registration, userId, ct);
            }

            if (waitingList)
            {
                position = (await PositionsAsync(db, userId, [id], ct)).GetValueOrDefault(id);
            }

            await tx.CommitAsync(ct);
            ev = loaded;
        }

        if (walletMove is not null)
        {
            await WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), [walletMove], ct);
        }

        if (waitingList)
        {
            await RecordAsync(actor, EventTypes.Resources.WaitingListJoined, ev, registration.UserId, null, ct);
            await emails.SendWaitingListJoinedAsync(ev, registration, position, ct);
        }
        else
        {
            await RecordAsync(actor, EventTypes.Resources.RegistrationCreated, ev, registration.UserId, null, ct);
            await emails.SendRegisteredAsync(ev, registration, ct);
        }

        return RegistrationResult.Ok;
    }

    /// <summary>The current user leaves the waiting list before the start.</summary>
    public async Task<RegistrationResult> LeaveWaitingListAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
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
                return RegistrationResult.Fail(RegistrationProblemCode.NotWaiting);
            }

            if (EventRegistrationRules.LeaveWaitingListProblem(State(loaded.Event!, 0), loaded.Status, clock.Now) is { } problem)
            {
                return RegistrationResult.Fail(problem);
            }

            EndWaiting(loaded, userId, null);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            (ev, registration) = (loaded.Event!, loaded);
        }

        await RecordAsync(actor, EventTypes.Resources.WaitingListLeft, ev, registration.UserId, null, ct);
        return RegistrationResult.Ok;
    }

    /// <summary>Removes an entry from the waiting list before the start ("manage events"); the user gets an email with the reason.</summary>
    public async Task<RegistrationResult> RemoveFromWaitingListAsync(ClaimsPrincipal actor, int registrationId, string? reason,
        CancellationToken ct = default)
    {
        var text = BookingAttributeRules.Clean(reason);
        if (text?.Length > EventRegistration.ReasonMaxLength)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.ReasonTooLong);
        }

        return await ManageAsync(actor, registrationId, EventTypes.Resources.WaitingListLeft, (registration, actorId) =>
        {
            if (EventRegistrationRules.LeaveWaitingListProblem(State(registration.Event!, 0), registration.Status, clock.Now) is { } problem)
            {
                return problem;
            }

            EndWaiting(registration, actorId, text);
            return null;
        }, (registration, _) => emails.SendWaitingListRemovedAsync(registration.Event!, registration, ct), text, ct);
    }

    /// <summary>
    /// Registers the first waiting users of the event, in order, as many as places are free; skips deactivated accounts. Call inside the
    /// transaction that freed the places; saves pending changes first so the count is current. Returns the promoted registrations for
    /// <see cref="NotifyPromotedAsync"/> after the commit.
    /// </summary>
    public async Task<List<EventRegistration>> PromoteAsync(ApplicationDbContext db, int eventId, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        var ev = await db.Events.Include(e => e.RegistrationRoles).FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            return [];
        }

        var free = EventRegistrationRules.PromotableCount(State(ev, (await ActiveCountsAsync(db, [eventId], ct)).GetValueOrDefault(eventId)), clock.Now);
        if (free == 0)
        {
            return [];
        }

        var promoted = await db.EventRegistrations
            .Where(r => r.EventId == eventId && r.Status == EventRegistrationStatus.Waiting
                        && db.Users.Any(u => u.Id == r.UserId && !u.IsDeactivated))
            .OrderBy(r => r.RegisteredAt).ThenBy(r => r.Id).Take(free).ToListAsync(ct);
        foreach (var r in promoted)
        {
            r.Status = EventRegistrationStatus.Registered;
            r.RegisteredAt = clock.UtcNow;
            r.ScheduledAt = clock.Now;
            r.ReminderSentAt = null;
            r.Event = ev;
            if (r.BudgetId is { } budgetId)
            {
                // The fee was reserved when joining; the reservation becomes a charge without a new budget check.
                db.Payments.Add(new Payment { EventRegistrationId = r.Id, Status = PaymentStatus.Paid, At = clock.UtcNow, BudgetId = budgetId });
            }
        }

        await db.SaveChangesAsync(ct);
        return promoted;
    }

    /// <summary>Records "waiting list left" for entries ended by an event change, after the commit.</summary>
    public async Task RecordWaitingListLeftAsync(ClaimsPrincipal? actor, Event ev, IEnumerable<EventRegistration> ended, string? reason,
        CancellationToken ct = default)
    {
        foreach (var registration in ended)
        {
            await RecordAsync(actor, EventTypes.Resources.WaitingListLeft, ev, registration.UserId, reason, ct);
        }
    }

    /// <summary>Records and sends the emails of entries ended by <see cref="EndWaitingListAsync"/> after the commit.</summary>
    public async Task NotifyClosedAsync(ClaimsPrincipal actor, Event ev, IEnumerable<EventRegistration> closed, CancellationToken ct = default)
    {
        foreach (var registration in closed)
        {
            await RecordAsync(actor, EventTypes.Resources.WaitingListLeft, ev, registration.UserId, null, ct);
            await emails.SendWaitingListEndedAsync(ev, registration, null, ct);
        }
    }

    /// <summary>Records and sends the emails of promotions after the commit. <paramref name="actor"/> is who freed the places; null for the system.</summary>
    public async Task NotifyPromotedAsync(ClaimsPrincipal? actor, IEnumerable<EventRegistration> promoted, CancellationToken ct = default)
    {
        foreach (var registration in promoted)
        {
            await RecordAsync(actor, EventTypes.Resources.WaitingListPromoted, registration.Event!, registration.UserId, null, ct);
            await emails.SendPromotedAsync(registration.Event!, registration, ct);
        }
    }

    /// <summary>
    /// Ends the waiting-list entries of events that have started and fills places that became free outside a user operation (e.g. a
    /// deleted account). Called every minute by <see cref="WaitingListService"/>. Returns the number of ended and promoted entries.
    /// </summary>
    public async Task<int> ProcessAsync(CancellationToken ct = default)
    {
        var now = clock.Now;
        List<EventRegistration> ended;
        List<EventRegistration> promoted = [];
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            // Read without the write lock first; most minutes have nothing to do.
            if (!await db.EventRegistrations.AnyAsync(r => r.Status == EventRegistrationStatus.Waiting && r.Event!.Start <= now, ct)
                && !await WithFreePlaces(db, now).AnyAsync(ct))
            {
                return 0;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            ended = await db.EventRegistrations.Include(r => r.Event)
                .Where(r => r.Status == EventRegistrationStatus.Waiting && r.Event!.Start <= now).ToListAsync(ct);
            foreach (var r in ended)
            {
                EndWaiting(r, null, null);
            }

            var withFreePlaces = await WithFreePlaces(db, now).ToListAsync(ct);
            foreach (var id in withFreePlaces)
            {
                promoted.AddRange(await PromoteAsync(db, id, ct));
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        foreach (var registration in ended)
        {
            await RecordAsync(null, EventTypes.Resources.WaitingListLeft, registration.Event!, registration.UserId, null, ct);
            await emails.SendWaitingListEndedAsync(registration.Event!, registration, null, ct);
        }

        await NotifyPromotedAsync(null, promoted, ct);
        return ended.Count + promoted.Count;
    }

    /// <summary>Upcoming events with free places and a waiting user whose account is active.</summary>
    private static IQueryable<int> WithFreePlaces(ApplicationDbContext db, DateTime now) =>
        db.Events
            .Where(e => e.Status == EventStatus.Scheduled && e.RegistrationEnabled && e.Start > now
                        && db.EventRegistrations.Any(r => r.EventId == e.Id && r.Status == EventRegistrationStatus.Waiting
                                                          && db.Users.Any(u => u.Id == r.UserId && !u.IsDeactivated))
                        && (e.Places == null
                            || db.EventRegistrations.Count(r => r.EventId == e.Id && r.Status == EventRegistrationStatus.Registered) < e.Places))
            .Select(e => e.Id);

    /// <summary>
    /// Called by the event change inside its transaction when registration is turned off: ends the waiting-list entries and returns
    /// them for <see cref="NotifyClosedAsync"/>.
    /// </summary>
    public async Task<List<EventRegistration>> EndWaitingListAsync(ApplicationDbContext db, int eventId, CancellationToken ct)
    {
        var list = await db.EventRegistrations.Where(r => r.EventId == eventId && r.Status == EventRegistrationStatus.Waiting).ToListAsync(ct);
        foreach (var r in list)
        {
            EndWaiting(r, null, null);
        }

        return list;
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
        List<EventRegistration> promoted;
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
            promoted = await PromoteAsync(db, id, ct);
            await tx.CommitAsync(ct);
            (ev, registration) = (loaded.Event!, loaded);
        }

        await RecordAsync(actor, EventTypes.Resources.RegistrationCancelled, ev, registration.UserId, null, ct);
        await emails.SendOwnCancellationAsync(ev, registration, ct);
        await NotifyPromotedAsync(actor, promoted, ct);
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

        List<EventRegistration> promoted = [];
        return await ManageAsync(actor, registrationId, EventTypes.Resources.RegistrationCancelled, (registration, actorId) =>
        {
            if (EventRegistrationRules.RemoveProblem(State(registration.Event!, 0), registration.Status, clock.Now) is { } problem)
            {
                return problem;
            }

            Cancel(registration, actorId, text);
            return null;
        }, async (registration, _) =>
        {
            await emails.SendRemovedAsync(registration.Event!, registration, ct);
            await NotifyPromotedAsync(actor, promoted, ct);
        }, text, ct, async (db, registration, _) =>
        {
            promoted = await PromoteAsync(db, registration.EventId, ct);
            return null;
        });
    }

    /// <summary>
    /// Sets or removes the payment mark of a registration with a fee above 0 ("manage events"). Setting it records the open amount as paid
    /// manually with optional <paramref name="details"/>; removing it removes the manual payments.
    /// </summary>
    public Task<RegistrationResult> SetPaidAsync(ClaimsPrincipal actor, int registrationId, bool paid, CancellationToken ct = default,
        string? details = null)
    {
        details = string.IsNullOrWhiteSpace(details) ? null : details.Trim();
        if (details?.Length > Payment.DetailsMaxLength)
        {
            return Task.FromResult(RegistrationResult.Fail(RegistrationProblemCode.PaymentDetailsTooLong));
        }

        return ManageAsync(actor, registrationId, null, (registration, actorId) =>
        {
            if (registration.Status is EventRegistrationStatus.Waiting or EventRegistrationStatus.WaitingEnded)
            {
                return RegistrationProblemCode.NotFound;
            }

            if (registration.BudgetId is not null)
            {
                return RegistrationProblemCode.ChargedToBudget;
            }

            return registration.Fee is > 0 ? null : RegistrationProblemCode.NoFee;
        }, null, null, ct, async (db, registration, actorId) =>
        {
            var subject = PaymentSubject.Registration(registration.Id);
            var fee = registration.Fee!.Value;
            var current = await PaymentLedger.StateAsync(db, subject, fee, ct);
            if (paid ? current.Open > 0 : current.Manual > 0)
            {
                await PaymentLedger.SyncAsync(db, subject, fee, actorId, clock.UtcNow, ct, manual: paid ? current.Manual + current.Open : 0m,
                    details: paid ? details : null, setDetails: true, before: current);
            }

            return null;
        });
    }

    /// <summary>
    /// The current user pays the open fee of their registration or waiting-list entry for event <paramref name="eventId"/> from the wallet.
    /// </summary>
    public async Task<RegistrationResult> PayFromWalletAsync(ClaimsPrincipal actor, int eventId, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        WalletMove? move;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var registration = await db.EventRegistrations.FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId, ct);
            if (registration is null || registration.Status is EventRegistrationStatus.Cancelled or EventRegistrationStatus.WaitingEnded)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            if (registration.BudgetId is not null)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.ChargedToBudget);
            }

            if (registration.Fee is not > 0)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NoFee);
            }

            if ((await PaymentLedger.StateAsync(db, PaymentSubject.Registration(registration.Id), registration.Fee.Value, ct)).Open == 0)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.AlreadyPaid);
            }

            if (await WalletProblemAsync(db, userId, ct) is { } problem)
            {
                return new RegistrationResult([problem]);
            }

            move = await PayAsync(db, registration, userId, ct);
            await tx.CommitAsync(ct);
        }

        if (move is not null)
        {
            await WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), [move], ct);
        }

        return RegistrationResult.Ok;
    }

    /// <summary>
    /// Refunds the manual payments of a cancelled registration or ended waiting-list entry to the wallet of its user ("Manage wallets").
    /// </summary>
    public async Task<RegistrationResult> RefundToWalletAsync(ClaimsPrincipal actor, int registrationId, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } actorId || !await permissions.HasPermissionAsync(actorId, Permissions.ManageWallets, ct))
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        WalletMove move;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var registration = await db.EventRegistrations.FirstOrDefaultAsync(r => r.Id == registrationId, ct);
            if (registration?.UserId is not { } userId)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotFound);
            }

            if (registration.Status is not (EventRegistrationStatus.Cancelled or EventRegistrationStatus.WaitingEnded))
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NotCancelled);
            }

            var subject = PaymentSubject.Registration(registration.Id);
            var fee = registration.Fee ?? 0m;
            var current = await PaymentLedger.StateAsync(db, subject, fee, ct);
            if (current.Manual <= 0 || registration.BudgetId is not null)
            {
                return RegistrationResult.Fail(RegistrationProblemCode.NothingToRefund);
            }

            await WalletLedger.RefundAsync(db, userId, subject, current.Manual, actorId, clock.UtcNow, ofManualPayment: true, ct);
            var latest = await PaymentLedger.LatestAsync(db, subject, ct);
            await PaymentLedger.SyncAsync(db, subject, fee, actorId, clock.UtcNow, ct, manual: 0m, details: latest?.Details, setDetails: true,
                before: current);
            await tx.CommitAsync(ct);
            move = new WalletMove(userId, WalletTransactionKind.Refund, current.Manual);
        }

        await WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), [move], ct);
        return RegistrationResult.Ok;
    }

    /// <summary>Pays the open fee of <paramref name="registration"/> from its user's wallet in the caller's transaction; saves.</summary>
    private async Task<WalletMove?> PayAsync(ApplicationDbContext db, EventRegistration registration, string actorId, CancellationToken ct)
    {
        var subject = PaymentSubject.Registration(registration.Id);
        var fee = registration.Fee ?? 0m;
        var before = await PaymentLedger.StateAsync(db, subject, fee, ct);
        var paid = await WalletLedger.PayAsync(db, registration.UserId!, subject, before.Open, actorId, clock.UtcNow, ct);
        await PaymentLedger.SyncAsync(db, subject, fee, actorId, clock.UtcNow, ct, before: before);
        return paid > 0 ? new WalletMove(registration.UserId!, WalletTransactionKind.Payment, paid) : null;
    }

    private static async Task<RegistrationProblem?> WalletProblemAsync(ApplicationDbContext db, string userId, CancellationToken ct)
    {
        var balance = await WalletLedger.BalanceAsync(db, userId, ct);
        return balance > 0
            ? null
            : new RegistrationProblem(RegistrationProblemCode.Wallet, BookingFields.Payment,
                new BookingProblem(BookingProblemCode.WalletBalanceTooLow, Field: BookingFields.Payment, Amount: balance));
    }

    /// <summary>
    /// Sets or removes the completion mark after the start ("manage events"). Setting it adds the event's completion roles the
    /// participant lacks; the actor needs no membership in them (checked when the event was saved). Removing it keeps the roles.
    /// </summary>
    public async Task<RegistrationResult> SetCompletedAsync(ClaimsPrincipal actor, int registrationId, bool completed, CancellationToken ct = default)
    {
        List<string> addedRoles = [];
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
            null, null, ct, async (db, registration, _) =>
            {
                // Anonymized registrations (deleted account) have nobody to give the roles to. Built-in roles are never granted on
                // completion (saving rejects them); an older or restored event that names one adds nothing.
                if (!completed || registration.UserId is not { } participantId)
                {
                    return null;
                }

                var builtIn = BuiltInRoles.All.Select(r => r.Id).ToList();
                var missing = await db.EventCompletionRoles
                    .Where(c => c.EventId == registration.EventId && !builtIn.Contains(c.RoleId)
                        && !db.UserRoles.Any(ur => ur.RoleId == c.RoleId && ur.UserId == participantId))
                    .Join(db.Roles, c => c.RoleId, r => r.Id, (c, r) => new { r.Id, r.Name })
                    .ToListAsync(ct);
                foreach (var role in missing.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    db.UserRoles.Add(new IdentityUserRole<string> { RoleId = role.Id, UserId = participantId });
                    addedRoles.Add(role.Name ?? role.Id);
                }

                return null;
            });
        if (result.Succeeded && addedRoles.Count > 0)
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var registration = await db.EventRegistrations.AsNoTracking().FirstAsync(r => r.Id == registrationId, ct);
            var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == registration.UserId, ct);
            foreach (var role in addedRoles)
            {
                await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Roles, EventTypes.Roles.MemberAdded,
                    EventActor.From(actor), EventSubject.User(user), new Dictionary<string, string> { [EventDetailKeys.Role] = role }), ct);
            }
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
        var list = await db.EventRegistrations.AsNoTracking()
            .Where(r => r.UserId == userId && r.Event!.End > now
                        && (showCancelled || r.Status == EventRegistrationStatus.Registered || r.Status == EventRegistrationStatus.Waiting))
            .OrderBy(r => r.Event!.Start).ThenBy(r => r.EventId)
            .Select(r => new
            {
                Item = new MyRegistration(r.EventId, r.Event!.LocalName(), r.Event.Start, r.Event.End, r.Status,
                    r.CancellationReason ?? (r.Event.Status == EventStatus.Cancelled ? r.Event.CancellationReason : null)),
                Automatic = r.Event.CancelledAutomatically && r.CancellationReason == null && r.CancelledById == null
                            && r.CancelledAt == r.Event.CancelledAt,
                Closed = r.Status == EventRegistrationStatus.WaitingEnded && r.CancelledById == null && r.CancellationReason == null
                         && r.Event.Status != EventStatus.Cancelled,
            })
            .ToListAsync(ct);
        var positions = await PositionsAsync(db, userId, list.Select(x => x.Item.EventId).ToList(), ct);
        return list.Select(x => x.Item with
            {
                CancellationReason = x.Automatic ? EventFormat.CancellationReason(null, true, localizer) : x.Item.CancellationReason,
                Position = positions.TryGetValue(x.Item.EventId, out var position) ? position : null,
                RegistrationClosed = x.Closed,
            })
            .ToList();
    }

    /// <summary>
    /// Called by the event cancellation inside its transaction: cancels all registrations, ends the waiting-list entries and returns both
    /// for the emails.
    /// </summary>
    public async Task<List<EventRegistration>> CancelAllAsync(ApplicationDbContext db, int eventId, string? actorId, string? reason,
        CancellationToken ct)
    {
        var list = await db.EventRegistrations
            .Where(r => r.EventId == eventId && (r.Status == EventRegistrationStatus.Registered || r.Status == EventRegistrationStatus.Waiting))
            .ToListAsync(ct);
        foreach (var r in list)
        {
            if (r.Status == EventRegistrationStatus.Waiting)
            {
                EndWaiting(r, actorId, reason);
            }
            else
            {
                Cancel(r, actorId, reason);
            }
        }

        return list;
    }

    /// <param name="actorId">Null when the entry ends because registration closed.</param>
    private void EndWaiting(EventRegistration registration, string? actorId, string? reason)
    {
        registration.Status = EventRegistrationStatus.WaitingEnded;
        registration.CancelledAt = clock.UtcNow;
        registration.CancelledById = actorId;
        registration.CancellationReason = reason;
    }

    private void Cancel(EventRegistration registration, string? actorId, string? reason)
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
    private async Task RecordAsync(ClaimsPrincipal? actor, string type, Event ev, string? participantId, string? reason, CancellationToken ct)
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

        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, actor is null ? null : EventActor.From(actor),
            new EventSubject(SubjectTypes.Event, ev.Id.ToString(CultureInfo.InvariantCulture), ev.Name), details), ct);
    }

    /// <summary>Problems of the chosen budget: purpose, a fee above 0, availability for the event start and budget.</summary>
    private async Task<List<RegistrationProblem>> ChargeProblemsAsync(ApplicationDbContext db, Event ev, string userId, RegistrationCharge? charge,
        int? registrationId, CancellationToken ct)
    {
        if (charge?.BudgetId is not { } budgetId)
        {
            return [];
        }

        var problems = await BudgetCharges.ProblemsAsync(db, budgetId, charge.Purpose, true, userId, ev.Start, ev.End,
            DateOnly.FromDateTime(clock.Now), ev.Fee ?? 0m, ct, excludeRegistrationId: registrationId);
        return problems.Select(p => new RegistrationProblem(RegistrationProblemCode.Budget, p.Field, p)).ToList();
    }

    /// <summary>
    /// True if <paramref name="registration"/> ended with the automatic cancellation of <paramref name="ev"/> (the cancellation sets the
    /// same time on the event and on the registrations it ends), not earlier by its user, a manager or the start.
    /// </summary>
    internal static bool EndedByAutomaticCancellation(Event ev, EventRegistration registration) =>
        ev.CancelledAutomatically && registration.CancellationReason is null && registration.CancelledById is null
        && registration.CancelledAt is not null && registration.CancelledAt == ev.CancelledAt;

    /// <param name="automaticReason">Shown for registrations ended by an automatic cancellation of the event; null if it was not cancelled so.</param>
    private static async Task<List<Participant>> ParticipantsAsync(ApplicationDbContext db, Event ev, string? automaticReason, CancellationToken ct)
    {
        var list = await db.EventRegistrations.AsNoTracking().Where(r => r.EventId == ev.Id).OrderBy(r => r.RegisteredAt).ToListAsync(ct);
        var registrationIds = list.Select(r => r.Id).ToList();
        var paid = await PaymentQueries.PaidRegistrationsAsync(db, registrationIds, ct);
        var latest = await db.Payments.AsNoTracking()
            .Where(p => p.EventRegistrationId != null && registrationIds.Contains(p.EventRegistrationId.Value))
            .GroupBy(p => p.EventRegistrationId!.Value)
            .Select(g => g.OrderByDescending(p => p.Id).First())
            .ToDictionaryAsync(p => p.EventRegistrationId!.Value, ct);
        // Registering again reuses the row: only refunds since the current registration count.
        var registeredAt = list.ToDictionary(r => r.Id, r => r.RegisteredAt);
        var refunded = (await db.WalletTransactions.AsNoTracking()
                .Where(t => t.EventRegistrationId != null && registrationIds.Contains(t.EventRegistrationId.Value) && t.Kind == WalletTransactionKind.Refund)
                .Select(t => new { Id = t.EventRegistrationId!.Value, t.At, t.Amount })
                .ToListAsync(ct))
            .Where(t => t.At >= registeredAt[t.Id])
            .GroupBy(t => t.Id)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));
        var budgets = await BudgetCharges.NamesAsync(db, list.Select(r => r.BudgetId), ct);
        var ids = list.SelectMany(r => new[] { r.UserId, r.CancelledById }).OfType<string>().Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (Person: new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), u.Email), ct);
        return list.Select(r =>
            {
                var u = r.UserId is { } userId && users.TryGetValue(userId, out var found) ? found : default;
                return new Participant(r.Id, u.Person, u.Email, r.RegisteredAt,
                    r.Status, r.CancelledAt, r.CancelledById is { } c && users.TryGetValue(c, out var cu) ? cu.Person : null,
                    r.CancellationReason ?? (EndedByAutomaticCancellation(ev, r) ? automaticReason : null), r.Fee, paid.TryGetValue(r.Id, out var paidAt) ? paidAt : null, r.CompletedAt, r.Answers)
                {
                    Budget = r.BudgetId is { } budgetId ? budgets.GetValueOrDefault(budgetId) : null,
                    Purpose = r.BudgetPurpose,
                    Payment = r.Fee is > 0 ? PaymentRules.State(r.Fee.Value, latest.GetValueOrDefault(r.Id)) : PaymentState.None,
                    PaymentDetails = latest.GetValueOrDefault(r.Id)?.Details,
                    Refunded = refunded.GetValueOrDefault(r.Id),
                };
            })
            .ToList();
    }

    /// <summary>Position of the user on the waiting list per event, for the events where the user is waiting.</summary>
    private static async Task<Dictionary<int, int>> PositionsAsync(ApplicationDbContext db, string userId, IReadOnlyCollection<int> ids,
        CancellationToken ct)
    {
        var own = await db.EventRegistrations.AsNoTracking()
            .Where(r => r.UserId == userId && ids.Contains(r.EventId) && r.Status == EventRegistrationStatus.Waiting)
            .Select(r => new { r.EventId, r.Id, r.RegisteredAt }).ToListAsync(ct);
        if (own.Count == 0)
        {
            return [];
        }

        var eventIds = own.Select(r => r.EventId).ToList();
        var waiting = await db.EventRegistrations.AsNoTracking()
            .Where(o => eventIds.Contains(o.EventId) && o.Status == EventRegistrationStatus.Waiting)
            .Select(o => new { o.EventId, o.Id, o.RegisteredAt }).ToListAsync(ct);
        return own.ToDictionary(r => r.EventId, r => 1 + waiting.Count(o => o.EventId == r.EventId
            && (o.RegisteredAt < r.RegisteredAt || (o.RegisteredAt == r.RegisteredAt && o.Id < r.Id))));
    }

    private static async Task<Dictionary<int, int>> ActiveCountsAsync(ApplicationDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct) =>
        await db.EventRegistrations
            .Where(r => ids.Contains(r.EventId) && r.Status == EventRegistrationStatus.Registered)
            .GroupBy(r => r.EventId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    private async Task<RegistrationUserState> UserStateAsync(ApplicationDbContext db, string userId, EventRegistrationStatus? registration,
        CancellationToken ct)
    {
        var roleIds = await permissions.RoleIdsOfAsync(userId, ct);
        var isAdmin = roleIds.Any(BuiltInRoles.HoldsAllPermissions);
        var canManage = isAdmin || await permissions.HasPermissionAsync(userId, Permissions.ManageEvents, ct);
        return new RegistrationUserState(roleIds, isAdmin, canManage, registration);
    }

    private static RegistrationEventState State(Event ev, int active) =>
        new(ev.Status, ev.Start, ev.End, ev.RegistrationEnabled, ev.RegistrationAccess,
            ev.RegistrationRoles.Select(r => r.RoleId).ToHashSet(), ev.Places, active);

    private static string? UserIdOf(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier);
}
