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
    EventRegistrationStatus? Registration);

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

    /// <summary>Payment deadline (UTC) while the registration awaits payment; null otherwise.</summary>
    public DateTime? AwaitingUntil { get; init; }

    /// <summary>Cancelled by the system because the fee was not paid in time.</summary>
    public bool ExpiredUnpaid { get; init; }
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

    /// <summary>Payment deadline (UTC) while the registration awaits payment; null otherwise.</summary>
    public DateTime? AwaitingUntil { get; init; }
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
    /// <summary>A waiting-list entry ended because registration closed (not left or removed).</summary>
    public bool RegistrationClosed { get; init; }

    /// <summary>Payment deadline (UTC) while the registration awaits payment; null otherwise.</summary>
    public DateTime? AwaitingUntil { get; init; }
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
    Microsoft.Extensions.Localization.IStringLocalizer<Resources.AppStrings> localizer,
    Microsoft.Extensions.Options.IOptionsMonitor<PaymentOptions> payments)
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
        return list
            .Where(e => EventRegistrationRules.CanView(State(e, counts.GetValueOrDefault(e.Id)),
                user with { Registration = own.TryGetValue(e.Id, out var s) ? s : null }))
            .Select(e => new EventOverviewItem(e.Id, e.LocalName(), e.Start, e.End, e.Fee, e.Places,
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
        var participants = user.CanManageEvents ? await ParticipantsAsync(db, ev, automaticReason, localizer["Payment_NotPaidInTime"].Value, ct) : [];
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
                AwaitingUntil = own.IsAwaitingPayment ? own.PaymentDueAt : null,
                ExpiredUnpaid = own.ExpiredUnpaid,
            },
            EventRegistrationRules.RegisterProblem(state, user, now),
            EventRegistrationRules.CancelOwnProblem(state, own?.Status, now) is null,
            user.CanManageEvents, participants)
        {
            Waiting = waiting,
            JoinProblem = EventRegistrationRules.JoinWaitingListProblem(state, user, now),
            CanLeaveWaitingList = EventRegistrationRules.LeaveWaitingListProblem(state, own?.Status, now) is null,
            MinimumParticipants = minimumShown ? ev.MinimumParticipants : null,
            MinimumDeadline = minimumShown ? EventMinimum.Deadline(ev.Start, ev.MinimumLead!, clock.Zone) : null,
            WalletBalance = await WalletLedger.BalanceAsync(db, userId, ct),
            CanManageWallets = await permissions.HasPermissionAsync(userId, Permissions.ManageWallets, ct),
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
    /// Puts the current user on the waiting list of a full event, to be notified of free places. Stores only the user, the time and the
    /// language; no answers, fee or payment. Joining again after leaving reuses the row.
    /// </summary>
    public Task<RegistrationResult> JoinWaitingListAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default) =>
        EnterAsync(actor, id, new Dictionary<string, string?>(), false, null, waitingList: true, ct);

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
        var leftWaitingList = false;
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

            var useWallet = !waitingList && charge is { UseWallet: true, BudgetId: null } && loaded.Fee is > 0;
            if (!waitingList)
            {
                var definitions = EventQuestions.Definitions(loaded.Questions);
                var answerProblems = BookingAttributeRules.Check(definitions, answers);
                if (answerProblems.Count > 0)
                {
                    return new RegistrationResult(answerProblems
                        .Select(p => new RegistrationProblem(RegistrationProblemCode.Answer, p.Field ?? "", p)).ToList());
                }

                var chargeProblems = await ChargeProblemsAsync(db, loaded, userId, charge, existing?.Id, ct);
                if (useWallet && await WalletProblemAsync(db, userId, ct) is { } walletProblem)
                {
                    chargeProblems.Add(walletProblem);
                }

                if (chargeProblems.Count > 0)
                {
                    return new RegistrationResult(chargeProblems);
                }
            }

            // Registering ends the user's waiting-list entry; the row becomes the registration.
            leftWaitingList = !waitingList && existing?.Status == EventRegistrationStatus.Waiting;

            registration = existing ?? new EventRegistration { EventId = id, UserId = userId };
            registration.RegisteredAt = clock.UtcNow;
            registration.ScheduledAt = clock.Now;
            registration.Status = waitingList ? EventRegistrationStatus.Waiting : EventRegistrationStatus.Registered;
            registration.CancelledAt = null;
            registration.CancelledById = null;
            registration.CancellationReason = null;
            registration.Fee = waitingList ? null : loaded.Fee;
            registration.Culture = LocalizationExtensions.SupportedCultures.Contains(culture) ? culture : LocalizationExtensions.DefaultCulture;
            registration.SendReminder = sendReminder;
            registration.ReminderSentAt = null;
            registration.CompletedAt = null;
            registration.CompletedById = null;
            registration.ConfirmedAt = null;
            registration.PaymentDueAt = null;
            registration.Answers = waitingList ? [] : EventQuestions.Answers(loaded.Questions, answers);
            registration.BudgetId = waitingList ? null : charge?.BudgetId;
            registration.BudgetPurpose = waitingList ? null : await BudgetCharges.StoredPurposeAsync(db, charge?.BudgetId, charge?.Purpose, ct);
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

            if (!waitingList)
            {
                await SetConfirmationAsync(db, registration, loaded, ct);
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
            await emails.SendWaitingListJoinedAsync(ev, registration, ct);
        }
        else
        {
            if (leftWaitingList)
            {
                await RecordAsync(actor, EventTypes.Resources.WaitingListRegistered, ev, registration.UserId, null, ct);
            }

            await RecordAsync(actor, EventTypes.Resources.RegistrationCreated, ev, registration.UserId, null, ct);
            await emails.SendRegisteredAsync(ev, registration, ct);
        }

        return RegistrationResult.Ok;
    }

    /// <summary>
    /// Confirms a registration saved now if nothing is open (no fee, budget charge, wallet covers it), otherwise sets its payment deadline
    /// (see <see cref="PaymentConfirmation"/>). Saves.
    /// </summary>
    private async Task SetConfirmationAsync(ApplicationDbContext db, EventRegistration registration, Event ev, CancellationToken ct)
    {
        var fee = registration.Fee ?? 0m;
        var state = fee > 0 ? await PaymentLedger.StateAsync(db, PaymentSubject.Registration(registration.Id), fee, ct) : PaymentState.None;
        if (PaymentConfirmation.ConfirmedWhenSaved(fee, state))
        {
            registration.ConfirmedAt = clock.UtcNow;
        }
        else
        {
            registration.PaymentDueAt = PaymentConfirmation.Deadline(clock.UtcNow, clock.ToUtc(ev.Start), payments.CurrentValue.Deadline);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Cancels registrations still awaiting payment at their deadline, without acting user ("not paid in time"); wallet payments are refunded
    /// by <see cref="Wallets.WalletRefundInterceptor"/> and the freed place is announced by <see cref="ProcessAsync"/>. Records each
    /// cancellation and emails the user. Returns the number of cancelled registrations.
    /// </summary>
    public async Task<int> ExpireUnpaidAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        List<EventRegistration> expired;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            // Read without the write lock first; most minutes have nothing to do.
            if (!await db.EventRegistrations.AnyAsync(r => r.Status == EventRegistrationStatus.Registered && r.ConfirmedAt == null
                                                           && r.PaymentDueAt <= now, ct))
            {
                return 0;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            expired = await db.EventRegistrations.Include(r => r.Event)
                .Where(r => r.Status == EventRegistrationStatus.Registered && r.ConfirmedAt == null && r.PaymentDueAt <= now)
                .ToListAsync(ct);
            foreach (var registration in expired)
            {
                registration.Status = EventRegistrationStatus.Cancelled;
                registration.CancelledAt = now;
                registration.CancelledById = null;
                registration.CancellationReason = null;
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        foreach (var registration in expired)
        {
            await RecordAsync(null, EventTypes.Resources.RegistrationPaymentExpired, registration.Event!, registration.UserId, null, ct);
            await emails.SendPaymentExpiredAsync(registration.Event!, registration, ct);
        }

        return expired.Count;
    }

    /// <summary>Records "registration confirmed" and emails the user for each registration that <paramref name="confirmed"/> names.</summary>
    private async Task NotifyConfirmedAsync(IReadOnlyCollection<PaymentSubject> confirmed, ClaimsPrincipal? actor, CancellationToken ct)
    {
        foreach (var subject in confirmed.Where(s => s.RegistrationId is not null).Distinct())
        {
            EventRegistration? registration;
            await using (var db = await dbFactory.CreateDbContextAsync(ct))
            {
                registration = await db.EventRegistrations.AsNoTracking().Include(r => r.Event)
                    .FirstOrDefaultAsync(r => r.Id == subject.RegistrationId, ct);
            }

            if (registration?.Event is null)
            {
                continue;
            }

            await RecordAsync(actor, EventTypes.Resources.RegistrationConfirmed, registration.Event, registration.UserId, null, ct);
            await emails.SendConfirmedAsync(registration.Event, registration, ct);
        }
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

    /// <summary>
    /// Ends the waiting-list entries of events that have started and notifies the waiting lists of events whose free places rose since the
    /// last notice (<see cref="Event.AnnouncedFreePlaces"/>), whatever freed them. Called every minute by <see cref="WaitingListService"/>.
    /// Returns the number of ended entries and notified events.
    /// </summary>
    public async Task<int> ProcessAsync(CancellationToken ct = default)
    {
        var now = clock.Now;
        List<EventRegistration> ended;
        List<(Event Event, List<EventRegistration> Waiting)> notices = [];
        List<WalletMove> refunds = [];
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            // Read without the write lock first; most minutes have nothing to do.
            if (!await db.EventRegistrations.AnyAsync(r => r.Status == EventRegistrationStatus.Waiting && r.Event!.Start <= now, ct)
                && (await ChangedFreePlacesAsync(db, tracked: false, ct)).Count == 0
                && !await LegacyWaiting(db).AnyAsync(ct))
            {
                return 0;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            refunds = await ReleaseLegacyWaitingAsync(db, ct);
            ended = await db.EventRegistrations.Include(r => r.Event)
                .Where(r => r.Status == EventRegistrationStatus.Waiting && r.Event!.Start <= now).ToListAsync(ct);
            foreach (var r in ended)
            {
                EndWaiting(r, null, null);
            }

            await db.SaveChangesAsync(ct);
            foreach (var (ev, free, waiting) in await ChangedFreePlacesAsync(db, tracked: true, ct))
            {
                if (waiting.Count > 0 && free > (ev.AnnouncedFreePlaces ?? 0))
                {
                    notices.Add((ev, waiting));
                }

                ev.AnnouncedFreePlaces = waiting.Count > 0 && free > 0 ? free : null;
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await WalletEvents.RecordAsync(events, dbFactory, null, refunds, ct);
        foreach (var registration in ended)
        {
            await RecordAsync(null, EventTypes.Resources.WaitingListLeft, registration.Event!, registration.UserId, null, ct);
            await emails.SendWaitingListEndedAsync(registration.Event!, registration, null, ct);
        }

        foreach (var (ev, waiting) in notices)
        {
            await RecordNotifiedAsync(ev, waiting.Count, ct);
            foreach (var registration in waiting)
            {
                await emails.SendPlaceFreeAsync(ev, registration, ct);
            }
        }

        return ended.Count + notices.Count;
    }

    /// <summary>
    /// Events whose free places differ from <see cref="Event.AnnouncedFreePlaces"/>, with the free places (see
    /// <see cref="EventRegistrationRules.AnnounceableFreePlaces"/>) and the active users on the waiting list, sorted by joining. The count
    /// is kept only while somebody waits; otherwise it is null. Read without the write lock to check whether anything is to do, and again
    /// inside the transaction with <paramref name="tracked"/> events.
    /// </summary>
    private async Task<List<(Event Event, int Free, List<EventRegistration> Waiting)>> ChangedFreePlacesAsync(ApplicationDbContext db,
        bool tracked, CancellationToken ct)
    {
        var now = clock.Now;
        var events = tracked ? db.Events : db.Events.AsNoTracking();
        var candidates = await events.Include(e => e.RegistrationRoles)
            .Where(e => e.AnnouncedFreePlaces != null
                        || (e.Status == EventStatus.Scheduled && e.RegistrationEnabled && e.Start > now
                            && db.EventRegistrations.Any(r => r.EventId == e.Id && r.Status == EventRegistrationStatus.Waiting)))
            .ToListAsync(ct);
        if (candidates.Count == 0)
        {
            return [];
        }

        var ids = candidates.Select(e => e.Id).ToList();
        var counts = await ActiveCountsAsync(db, ids, ct);
        var waiting = (await db.EventRegistrations.AsNoTracking()
                .Where(r => ids.Contains(r.EventId) && r.Status == EventRegistrationStatus.Waiting
                            && db.Users.Any(u => u.Id == r.UserId && !u.IsDeactivated))
                .OrderBy(r => r.RegisteredAt).ThenBy(r => r.Id).ToListAsync(ct))
            .ToLookup(r => r.EventId);
        List<(Event, int, List<EventRegistration>)> changed = [];
        foreach (var ev in candidates)
        {
            var free = EventRegistrationRules.AnnounceableFreePlaces(State(ev, counts.GetValueOrDefault(ev.Id)), now);
            var entries = waiting[ev.Id].ToList();
            if ((entries.Count > 0 && free > 0 ? free : (int?)null) != ev.AnnouncedFreePlaces)
            {
                changed.Add((ev, free, entries));
            }
        }

        return changed;
    }

    /// <summary>
    /// Waiting-list entries that paid the fee from the wallet when joining (before the list only notified of free places). The migration
    /// cleared fee, answers and budget of all other entries; new entries have no fee.
    /// </summary>
    private static IQueryable<EventRegistration> LegacyWaiting(ApplicationDbContext db) =>
        db.EventRegistrations.Where(r => r.Status == EventRegistrationStatus.Waiting && r.Fee != null);

    /// <summary>
    /// Refunds the wallet payments of <see cref="LegacyWaiting"/> entries and clears fee, answers and budget, once. Returns the refunds for
    /// the event log.
    /// </summary>
    private async Task<List<WalletMove>> ReleaseLegacyWaitingAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var legacy = await LegacyWaiting(db).ToListAsync(ct);
        List<WalletMove> refunds = [];
        foreach (var r in legacy)
        {
            var subject = PaymentSubject.Registration(r.Id);
            if (r.UserId is { } userId && await WalletLedger.PaidAsync(db, subject, ct) is var paid and > 0)
            {
                var latest = await PaymentLedger.LatestAsync(db, subject, ct);
                WalletLedger.Add(db, userId, WalletTransactionKind.Refund, paid, subject, null, clock.UtcNow);
                db.Payments.Add(new Payment
                {
                    EventRegistrationId = r.Id, Status = PaymentStatus.NotPaid, At = clock.UtcNow, ManualAmount = 0m, WalletAmount = 0m,
                    Details = latest?.Details,
                });
                refunds.Add(new WalletMove(userId, WalletTransactionKind.Refund, paid));
            }

            (r.Fee, r.BudgetId, r.BudgetPurpose, r.Answers) = (null, null, null, []);
        }

        await db.SaveChangesAsync(ct);
        return refunds;
    }

    private async Task RecordNotifiedAsync(Event ev, int count, CancellationToken ct) =>
        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, EventTypes.Resources.WaitingListNotified, null,
            new EventSubject(SubjectTypes.Event, ev.Id.ToString(CultureInfo.InvariantCulture), ev.Name),
            new Dictionary<string, string>
            {
                [EventDetailKeys.Interval] = BlockedTimeFormat.InvariantPeriod(ev.Start, ev.End),
                [EventDetailKeys.Count] = count.ToString(CultureInfo.InvariantCulture),
            }), ct);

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

            // Expired unpaid: the place may be taken again; a late payment must not be recorded silently.
            if (paid && registration.ExpiredUnpaid)
            {
                return RegistrationProblemCode.NotRegistered;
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
    /// The current user pays the open fee of their registration for event <paramref name="eventId"/> from the wallet.
    /// </summary>
    public async Task<RegistrationResult> PayFromWalletAsync(ClaimsPrincipal actor, int eventId, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return RegistrationResult.Fail(RegistrationProblemCode.NotAllowed);
        }

        WalletMove? move;
        List<PaymentSubject> confirmed;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var registration = await db.EventRegistrations.FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId, ct);
            if (registration is not { Status: EventRegistrationStatus.Registered })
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
            confirmed = [.. db.Confirmed];
        }

        if (move is not null)
        {
            await WalletEvents.RecordAsync(events, dbFactory, EventActor.From(actor), [move], ct);
        }

        await NotifyConfirmedAsync(confirmed, actor, ct);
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
                AwaitingUntil = r.Status == EventRegistrationStatus.Registered && r.ConfirmedAt == null ? r.PaymentDueAt : null,
                Expired = r.Status == EventRegistrationStatus.Cancelled && r.CancelledById == null && r.ConfirmedAt == null
                          && r.PaymentDueAt != null && r.CancelledAt >= r.PaymentDueAt,
                Closed = r.Status == EventRegistrationStatus.WaitingEnded && r.CancelledById == null && r.CancellationReason == null
                         && r.Event.Status != EventStatus.Cancelled,
            })
            .ToListAsync(ct);
        return list.Select(x => x.Item with
            {
                CancellationReason = x.Automatic ? EventFormat.CancellationReason(null, true, localizer)
                    : x.Item.CancellationReason ?? (x.Expired ? localizer["Payment_NotPaidInTime"].Value : null),
                RegistrationClosed = x.Closed,
                AwaitingUntil = x.AwaitingUntil,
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
        List<PaymentSubject> confirmed;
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
            confirmed = [.. db.Confirmed];
        }

        if (logType is not null)
        {
            await RecordAsync(actor, logType, registration.Event!, registration.UserId, reason, ct);
        }

        if (after is not null)
        {
            await after(registration, actorId);
        }

        await NotifyConfirmedAsync(confirmed, actor, ct);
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
    /// <param name="notPaidInTime">Shown for registrations cancelled because the fee was not paid by the deadline.</param>
    private static async Task<List<Participant>> ParticipantsAsync(ApplicationDbContext db, Event ev, string? automaticReason, string notPaidInTime,
        CancellationToken ct)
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
                    r.CancellationReason ?? (EndedByAutomaticCancellation(ev, r) ? automaticReason : r.ExpiredUnpaid ? notPaidInTime : null), r.Fee, paid.TryGetValue(r.Id, out var paidAt) ? paidAt : null, r.CompletedAt, r.Answers)
                {
                    Budget = r.BudgetId is { } budgetId ? budgets.GetValueOrDefault(budgetId) : null,
                    Purpose = r.BudgetPurpose,
                    Payment = r.Fee is > 0 ? PaymentRules.State(r.Fee.Value, latest.GetValueOrDefault(r.Id)) : PaymentState.None,
                    PaymentDetails = latest.GetValueOrDefault(r.Id)?.Details,
                    Refunded = refunded.GetValueOrDefault(r.Id),
                    AwaitingUntil = r.IsAwaitingPayment ? r.PaymentDueAt : null,
                };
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
