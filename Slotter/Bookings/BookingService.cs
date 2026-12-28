using Slotter.Payments;
using Slotter.Wallets;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Localization;
using Slotter.OpeningHours;
using Slotter.Budgets;
using Slotter.Resources;
using Microsoft.Extensions.Localization;

namespace Slotter.Bookings;

/// <summary>
/// Input of a new or changed booking. Times are local; <see cref="Attributes"/> maps attribute keys to raw values, <see cref="Fields"/> the
/// keys of booking fields asked when booking (<see cref="BookingFieldRules.Key"/>).
/// </summary>
/// <param name="UserId">The user the booking is for. Ignored on change: the booking keeps its user.</param>
public sealed record BookingRequest(
    string UserId,
    DateTime Start,
    DateTime End,
    int ResourceId,
    IReadOnlyList<int> ValueIds,
    string? Note = null,
    IReadOnlyDictionary<string, string?>? Attributes = null,
    bool SendReminder = true,
    IReadOnlyDictionary<string, string?>? Fields = null,
    int? BudgetId = null,
    string? BudgetPurpose = null,
    bool UseWallet = false);

/// <param name="Rates">Prices per hour and per day of the booking.</param>
/// <param name="Price">Total of the interval.</param>
public sealed record BookingPriceLine(int ResourceId, string ResourceName, PriceRates Rates, decimal Price);

/// <summary>
/// Result of a check without saving: problems and, if the resource exists, its price. <see cref="Warnings"/>: overridden rules;
/// they do not prevent saving.
/// </summary>
public sealed record BookingCheck(IReadOnlyList<BookingProblem> Problems, BookingPriceLine? Line, IReadOnlyList<BookingProblem>? Warnings = null)
{
    public IReadOnlyList<BookingProblem> Warnings { get; init; } = Warnings ?? [];

    public bool Succeeded => Problems.Count == 0;

    public decimal Total => Line?.Price ?? 0m;
}

/// <summary>A user named on a booking. Null on the booking means the account was deleted.</summary>
public sealed record BookingPerson(string Id, string UserName, string? FullName)
{
    public string Display => FullName is null ? UserName : $"{FullName} ({UserName})";

    /// <summary>Text of a person in user fields; one delegate for the field text and its search (see SelectedFirstSearch).</summary>
    public static string Describe(BookingPerson? person) => person?.Display ?? "";
}

/// <param name="Booking">With values and attributes; not tracked.</param>
/// <param name="CancelProblem">Why the current user cannot cancel; null if they can.</param>
/// <param name="SelfCancelUntil">Last moment the user the booking is for may cancel it; null if they cannot.</param>
public sealed record BookingDetails(
    Booking Booking,
    BookingPerson? User,
    BookingPerson? BookedBy,
    BookingPerson? CancelledBy,
    BookingPerson? ChangedBy,
    BookingProblem? CancelProblem,
    bool CanChange,
    DateTime? SelfCancelUntil,
    IReadOnlyList<BookingHistoryEntry> History,
    EventLink? Event = null,
    BookingCompletion? Completion = null,
    BookingPayment? Payment = null,
    bool CanSetPayment = false,
    bool CancelledAutomatically = false)
{
    public BookingCompletion Completion { get; init; } = Completion ?? BookingCompletion.None;

    /// <summary>"Pay from wallet" is offered; <see cref="WalletBalance"/> is the balance of the booking's user.</summary>
    public bool CanPayFromWallet { get; init; }

    public decimal WalletBalance { get; init; }

    /// <summary>"Refund to wallet" is offered (cancelled, manual payments left, "Manage wallets").</summary>
    public bool CanRefundToWallet { get; init; }

    public bool CanCancel => CancelProblem is null;

    public bool IsOwn(string userId) => Booking.UserId == userId;
}

/// <param name="Payment">Null for bookings with total 0, which have no payment status.</param>
/// <param name="PaidVia">Name of the budget the booking is charged to; null if not charged.</param>
public sealed record BookingSummary(int Id, DateTime Start, DateTime End, string Resource, BookingPerson? User,
    BookingPerson? BookedBy, bool Cancelled, decimal Total, EventLink? Event = null, PaymentStatus? Payment = null, string? PaidVia = null)
{
    /// <summary>Open amount of a booking that is not paid.</summary>
    public decimal Open { get; init; }

    /// <summary>Payment deadline (UTC) while the booking awaits payment; null otherwise.</summary>
    public DateTime? AwaitingUntil { get; init; }

    /// <summary>Cancelled by the system because it was not paid in time.</summary>
    public bool ExpiredUnpaid { get; init; }
}

/// <summary>Current payment status of a booking; <see cref="At"/> and <see cref="By"/> are null while it was never set.</summary>
/// <param name="Budget">Name of the budget of a charged booking ("paid via"); null otherwise.</param>
/// <param name="Wallet">Paid from the wallet.</param>
/// <param name="Manual">Paid manually.</param>
/// <param name="Open">Not covered yet.</param>
/// <param name="Details">Payment details of the manual payment; shown to staff only.</param>
/// <param name="Refunded">Refunded to the wallet after a cancellation or a lower total.</param>
public sealed record BookingPayment(PaymentStatus Status, DateTime? At, BookingPerson? By, string? Budget = null, decimal Wallet = 0m,
    decimal Manual = 0m, decimal Open = 0m, string? Details = null, decimal Refunded = 0m);

/// <summary>A budget offered as payment source with its remaining amount; <see cref="Selectable"/> is false if it cannot take the total.</summary>
public sealed record PaymentBudget(int Id, string Name, decimal Remaining, bool Selectable,
    BudgetPurposeMode PurposeMode = BudgetPurposeMode.Required);

/// <summary>The event a booking belongs to.</summary>
public sealed record EventLink(int Id, string Name);

/// <summary>
/// A history entry; <see cref="Actor"/> is null after the account was deleted, or when the entry was <see cref="Automatic"/>
/// (cancelled with its event because the event's minimum of participants was not reached).
/// </summary>
public sealed record BookingHistoryEntry(int Id, DateTime At, BookingPerson? Actor, BookingChangeKind Kind, IReadOnlyList<BookingFieldChange> Fields,
    bool Automatic = false);

/// <summary>Filter of the list of all bookings. Dates are local days; null = no limit.</summary>
/// <param name="Payment">Only bookings with a total above 0 and this payment status; null = all.</param>
/// <param name="PaidViaBudget">Only bookings charged to a budget.</param>
/// <param name="PaidFromWallet">Only bookings with a payment from the wallet that was not refunded.</param>
/// <param name="AwaitingPayment">Only bookings awaiting payment (see <see cref="PaymentConfirmation"/>).</param>
public sealed record BookingFilter(DateTime? From = null, DateTime? To = null, int? ResourceId = null, string? Search = null,
    bool IncludeCancelled = false, PaymentStatus? Payment = null, bool PaidViaBudget = false, bool PaidFromWallet = false,
    bool AwaitingPayment = false);

public sealed record BookingPage(IReadOnlyList<BookingSummary> Items, int Total);

/// <summary>
/// A blocked time that blocks all instances of one resource, or one member of the set <see cref="ResourceId"/> (<see cref="Member"/>,
/// <see cref="Resource"/> is then the member), as shown on the booking page.
/// </summary>
public sealed record BlockedTimeNotice(int ResourceId, string Resource, DateTime Start, DateTime? End, string Reason, bool Member = false)
{
    /// <summary>The blocked time overlaps the interval from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public bool Overlaps(DateTime start, DateTime end) => Start < end && (End is null || start < End);

    /// <summary>
    /// The blocked time concerns <paramref name="resourceId"/>, the resource of the booking, and overlaps its interval. A blocked member
    /// leaves other instances of its set, so it never conflicts.
    /// </summary>
    public bool ConflictsWith(int resourceId, DateTime start, DateTime end) => !Member && ResourceId == resourceId && Overlaps(start, end);
}

public sealed record BookableResource(int Id, string Name, int? GroupId, string? Group, int SlotMinutes);

/// <summary>
/// Creates, changes and cancels bookings. Resource rules come from <see cref="ResourceService.CheckBookingAsync"/>,
/// the instance limit from <see cref="BookingConflicts"/>, cancel and change rights from <see cref="BookingPolicy"/>.
/// </summary>
public sealed partial class BookingService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ResourceService resources,
    PermissionStore permissions,
    LocalClock clock,
    IOptionsMonitor<BookingsOptions> options,
    BookingEmailSender emails,
    IEventRecorder events,
    IStringLocalizer<AppStrings> localizer,
    OpeningHoursService openingHours,
    IOptionsMonitor<PaymentOptions> payments,
    ILogger<BookingService> logger)
{
    /// <param name="Resource">Null if the requested resource does not exist.</param>
    /// <param name="IgnoresBuffers">The booking user holds "Ignore buffer times": buffer conflicts go to <see cref="Warnings"/>.</param>
    /// <param name="Fields">Fields asked when booking the resource, in display order.</param>
    private sealed record Plan(Resource? Resource, List<ResourceOptionValue> Values, List<BookingProblem> Problems, List<BookingProblem> Warnings,
        bool IgnoresBuffers, List<BookingField> Fields)
    {
        public BookingPriceLine? Line(DateTime start, DateTime end)
        {
            if (Resource is null)
            {
                return null;
            }

            var rates = PriceCalculator.Rates(Resource, Values);
            return new BookingPriceLine(Resource.Id, Resource.LocalName(), rates,
                end > start ? BookingPrice.For(rates.PerHour, rates.PerDay, start, end) : 0m);
        }
    }

    public IReadOnlyList<BookingAttributeDefinition> Attributes => options.CurrentValue.Attributes;

    /// <summary>Checks a new booking by <paramref name="actor"/> for <see cref="BookingRequest.UserId"/> without saving it.</summary>
    public async Task<BookingCheck> CheckAsync(ClaimsPrincipal actor, BookingRequest request, CancellationToken ct = default)
    {
        var plan = await PlanAsync(UserId(actor), request, unchangedStart: null, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        plan.Problems.AddRange(await ConflictsAsync(db, plan, request.Start, request.End, excludeId: null, unblocked: false, ct));
        var line = plan.Line(request.Start, request.End);
        plan.Problems.AddRange(await BudgetProblemsAsync(db, request, line?.Price ?? 0m, null, ct));
        if (request is { UseWallet: true, BudgetId: null } && line?.Price > 0 && await WalletProblemAsync(db, request.UserId, ct) is { } wallet)
        {
            plan.Problems.Add(wallet);
        }

        return new BookingCheck(plan.Problems, line, plan.Warnings);
    }

    /// <summary>Checks a change of booking <paramref name="id"/> without saving it.</summary>
    public async Task<BookingCheck> CheckChangeAsync(ClaimsPrincipal actor, int id, BookingRequest request, CancellationToken ct = default)
    {
        var (booking, problem) = await ChangeableAsync(actor, id, ct);
        if (problem is not null)
        {
            return new BookingCheck([problem], null);
        }

        request = request with { UserId = booking!.UserId! };
        var plan = await PlanAsync(UserId(actor), request, booking.Start, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        plan.Problems.AddRange(await ConflictsAsync(db, plan, request.Start, request.End, id, Unblocked(booking, request), ct));
        var line = plan.Line(request.Start, request.End);
        plan.Problems.AddRange(await BudgetProblemsAsync(db, request, line?.Price ?? 0m, booking, ct));
        return new BookingCheck(plan.Problems, line, plan.Warnings);
    }

    /// <summary>Saves a new booking by <paramref name="actor"/> after all checks, records it and sends the confirmation.</summary>
    public async Task<BookingResult> CreateAsync(ClaimsPrincipal actor, BookingRequest request, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var plan = await PlanAsync(actorId, request, unchangedStart: null, ct);
        if (plan.Problems.Count > 0)
        {
            return new BookingResult(plan.Problems);
        }

        var culture = CultureInfo.CurrentUICulture.Name;
        var rates = PriceCalculator.Rates(plan.Resource!, plan.Values);
        var booking = new Booking
        {
            ResourceId = plan.Resource!.Id,
            ResourceName = plan.Resource.Name,
            ResourceNameTranslations = Localized.NameSnapshot(plan.Resource),
            PricePerHour = rates.PerHour,
            PricePerDay = rates.PerDay,
            UserId = request.UserId,
            BookedById = actorId,
            Start = request.Start,
            End = request.End,
            Note = BookingAttributeRules.Clean(request.Note),
            CreatedAt = clock.UtcNow,
            ScheduledAt = clock.Now,
            SendReminder = request.SendReminder,
            Culture = LocalizationExtensions.SupportedCultures.Contains(culture) ? culture : LocalizationExtensions.DefaultCulture,
            Values = Values(plan),
            Attributes = BookingAttributeRules.Resolve(Attributes, request.Attributes ?? new Dictionary<string, string?>(),
                CultureInfo.CurrentUICulture),
            FieldValues = BookingFieldRules.Resolve(plan.Fields, request.Fields, BookingFieldGiver.User, actorId),
            BudgetId = request.BudgetId,
            BudgetPurpose = request.BudgetId is null ? null : BudgetRules.CleanPurpose(request.BudgetPurpose),
        };

        WalletMove? walletMove;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            // The transaction takes the write lock (WriteLock) before the conflict and budget queries,
            // so a concurrent request waits and then sees this booking.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var conflicts = await ConflictsAsync(db, plan, request.Start, request.End, excludeId: null, unblocked: false, ct);
            conflicts.AddRange(await BudgetProblemsAsync(db, request, booking.Total, null, ct));
            if (request is { UseWallet: true, BudgetId: null } && booking.Total > 0 && await WalletProblemAsync(db, request.UserId, ct) is { } wallet)
            {
                conflicts.Add(wallet);
            }

            if (conflicts.Count > 0)
            {
                return new BookingResult(conflicts);
            }

            booking.BudgetPurpose = await BudgetCharges.StoredPurposeAsync(db, booking.BudgetId, booking.BudgetPurpose, ct);
            db.Bookings.Add(booking);
            await db.SaveChangesAsync(ct);
            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Created));
            if (booking.BudgetId is { } budgetId)
            {
                db.Payments.Add(new Payment { BookingId = booking.Id, Status = PaymentStatus.Paid, At = clock.UtcNow, ById = actorId, BudgetId = budgetId });
            }

            await db.SaveChangesAsync(ct);
            walletMove = await PayNewBookingAsync(db, booking, request.UseWallet, actorId, ct);
            await SetConfirmationAsync(db, booking, ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Bookings.Created, booking, null, ct);
        if (walletMove is not null)
        {
            await RecordWalletAsync(actor, [walletMove], ct);
        }

        if (booking.BudgetId is not null || walletMove?.Amount >= booking.Total)
        {
            await RecordPaymentAsync(actor, booking, PaymentStatus.Paid, ct);
        }

        await NotifyAsync(EmailTypes.BookingConfirmation, booking, actorId, ct);
        return new BookingResult([], booking.Id, plan.Warnings);
    }

    /// <summary>
    /// Changes a booking of another user (staff only). Checked like a new booking with <paramref name="actor"/> as booking user,
    /// excluding the booking itself from conflicts; an unchanged start may lie in the past. Prices are recomputed.
    /// <paramref name="changedAt"/> is <see cref="Booking.ChangedAt"/> of the version the form was opened with; if the booking was
    /// changed since, nothing is saved (<see cref="BookingProblemCode.ChangedMeanwhile"/>).
    /// </summary>
    public async Task<BookingResult> ChangeAsync(ClaimsPrincipal actor, int id, DateTime? changedAt, BookingRequest request,
        CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var (current, problem) = await ChangeableAsync(actor, id, ct);
        if (problem is not null)
        {
            return BookingResult.Fail(problem);
        }

        request = request with { UserId = current!.UserId! };
        var plan = await PlanAsync(actorId, request, current.Start, ct);
        if (plan.Problems.Count > 0)
        {
            return new BookingResult(plan.Problems);
        }

        Booking booking;
        List<BookingFieldChange> fields;
        List<WalletMove> moves;
        PaymentSync? sync;
        List<PaymentSubject> confirmed;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded is null || loaded.IsCancelled || loaded.ChangedAt != changedAt)
            {
                // Deleted, cancelled or changed since the form was opened: the caller reloads.
                return BookingResult.Fail(loaded switch
                {
                    null => BookingProblemCode.BookingNotFound,
                    { IsCancelled: true } => BookingProblemCode.Cancelled,
                    _ => BookingProblemCode.ChangedMeanwhile,
                });
            }

            booking = loaded;
            var conflicts = await ConflictsAsync(db, plan, request.Start, request.End, id, Unblocked(loaded, request), ct);
            conflicts.AddRange(await BudgetProblemsAsync(db, request, plan.Line(request.Start, request.End)?.Price ?? 0m, loaded, ct));
            if (conflicts.Count > 0)
            {
                return new BookingResult(conflicts);
            }

            var before = BookingHistory.Snapshot(booking, localizer);
            var paymentBefore = await PaymentLedger.StateAsync(db, PaymentSubject.Booking(id), booking.Total, ct);
            var (oldBudget, oldPurpose) = (booking.BudgetId, booking.BudgetPurpose);
            Apply(booking, request, plan, actorId);
            booking.BudgetPurpose = await BudgetCharges.StoredPurposeAsync(db, booking.BudgetId, booking.BudgetPurpose, ct);
            fields = BookingHistory.Compare(before, BookingHistory.Snapshot(booking, localizer));
            fields.AddRange(await ChargeChangesAsync(db, booking, oldBudget, oldPurpose, actorId, ct));
            var settlement = Settle(booking, paymentBefore, request.UseWallet);
            // An empty wallet blocks only turning the wallet on; a booking already paid from it keeps the rest open.
            if (settlement.Pay && paymentBefore.Wallet == 0 && booking.UserId is { } walletUser && await WalletProblemAsync(db, walletUser, ct) is { } wallet)
            {
                return new BookingResult([wallet]);
            }

            if (fields.Count == 0 && !settlement.Any)
            {
                // Nothing changed: no save, no event, no email.
                return new BookingResult([], booking.Id, plan.Warnings);
            }

            AdjustConfirmation(db, booking);
            await db.SaveChangesAsync(ct);
            (moves, sync) = await ApplySettlementAsync(db, booking, paymentBefore, settlement, actorId, ct);
            if (sync is not null && !fields.Any(f => f.Field == BookingFields.Budget))
            {
                fields.AddRange(sync.Changes);
            }

            if (fields.Count > 0)
            {
                db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Changed, fields));
                await db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
            confirmed = [.. db.Confirmed];
        }

        if (fields.Count == 0)
        {
            // Only the settlement changed (e.g. the wallet paid the rest): no change event or email, but a confirmation counts.
            await NotifyConfirmedAsync(confirmed, actor, actorId, ct);
            return new BookingResult([], booking.Id, plan.Warnings);
        }

        await RecordAsync(actor, EventTypes.Bookings.Changed, booking, fields.Select(f => f.Field).ToList(), ct);
        await RecordWalletAsync(actor, moves, ct);
        if (fields.Any(f => f.Field == BookingFields.Budget))
        {
            await RecordPaymentAsync(actor, booking, booking.BudgetId is null ? sync?.After.Status ?? PaymentStatus.NotPaid : PaymentStatus.Paid, ct);
        }
        else if (sync is { StatusChanged: true })
        {
            await RecordPaymentAsync(actor, booking, sync.After.Status, ct);
        }

        await NotifyAsync(EmailTypes.BookingChanged, booking, actorId, ct);
        await NotifyConfirmedAsync(confirmed, actor, actorId, ct);
        return new BookingResult([], booking.Id, plan.Warnings);
    }

    /// <summary>Marks a booking as cancelled if <see cref="BookingPolicy.CancelProblem"/> allows it.</summary>
    public async Task<BookingResult> CancelAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        Booking booking;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded is null || !await MaySeeAsync(db, who, loaded, ct))
            {
                return BookingResult.Fail(BookingProblemCode.BookingNotFound);
            }

            if (loaded.EventId is not null)
            {
                return BookingResult.Fail(BookingProblemCode.BelongsToEvent);
            }

            booking = loaded;
            var deadline = await DeadlineAsync(db, booking, ct);
            if (BookingPolicy.CancelProblem(who, booking.UserId, booking.Start, booking.End, booking.IsCancelled, deadline, clock.Now) is { } problem)
            {
                return BookingResult.Fail(problem);
            }

            booking.CancelledAt = clock.UtcNow;
            booking.CancelledById = actorId;
            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Cancelled));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Bookings.Cancelled, booking, null, ct);
        await NotifyAsync(EmailTypes.BookingCancelled, booking, actorId, ct);
        return new BookingResult([], booking.Id);
    }

    /// <summary>
    /// Marks a booking with a total above 0 as paid or not paid ("book for others"). Paid records the open amount as paid manually with
    /// optional <paramref name="details"/>; not paid removes the manual payments, payments from the wallet stay. Each change adds a
    /// <see cref="Payment"/>, a history entry and an event log entry; setting the current status again changes nothing.
    /// </summary>
    public async Task<BookingResult> SetPaidAsync(ClaimsPrincipal actor, int id, bool paid, CancellationToken ct = default, string? details = null)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        details = string.IsNullOrWhiteSpace(details) ? null : details.Trim();
        if (details?.Length > Payment.DetailsMaxLength)
        {
            return BookingResult.Fail(BookingProblemCode.PaymentDetailsTooLong);
        }

        Booking booking;
        PaymentSync sync;
        List<PaymentSubject> confirmed;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded is null || !await MaySeeAsync(db, who, loaded, ct))
            {
                return BookingResult.Fail(BookingProblemCode.BookingNotFound);
            }

            if (!who.IsStaff)
            {
                return BookingResult.Fail(BookingProblemCode.NotAllowed);
            }

            if (loaded.Total <= 0)
            {
                return BookingResult.Fail(BookingProblemCode.NoPayment);
            }

            if (loaded.BudgetId is not null)
            {
                return BookingResult.Fail(BookingProblemCode.ChargedToBudget);
            }

            // Expired unpaid: the instance may be booked again; a late payment must not be recorded silently.
            if (paid && loaded.ExpiredUnpaid)
            {
                return BookingResult.Fail(BookingProblemCode.Cancelled);
            }

            booking = loaded;
            var subject = PaymentSubject.Booking(id);
            var current = await PaymentLedger.StateAsync(db, subject, booking.Total, ct);
            if (paid ? current.Open == 0 : current.Manual == 0)
            {
                return new BookingResult([], id);
            }

            sync = await PaymentLedger.SyncAsync(db, subject, booking.Total, actorId, clock.UtcNow, ct,
                manual: paid ? current.Manual + current.Open : 0m, details: paid ? details : null, setDetails: true, before: current);
            AddPaymentHistory(db, id, actorId, sync);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            confirmed = [.. db.Confirmed];
        }

        await RecordPaymentAsync(actor, booking, sync.After.Status, ct);
        await NotifyConfirmedAsync(confirmed, actor, actorId, ct);
        return new BookingResult([], id);
    }

    /// <summary>
    /// Confirms a booking saved for the first time if nothing is open (amount 0, budget charge, wallet covers it), otherwise sets its
    /// payment deadline (see <see cref="PaymentConfirmation"/>). Saves.
    /// </summary>
    private async Task SetConfirmationAsync(ApplicationDbContext db, Booking booking, CancellationToken ct)
    {
        var state = booking.Total > 0 ? await PaymentLedger.StateAsync(db, PaymentSubject.Booking(booking.Id), booking.Total, ct) : PaymentState.None;
        if (PaymentConfirmation.ConfirmedWhenSaved(booking.Total, state))
        {
            booking.ConfirmedAt = clock.UtcNow;
        }
        else
        {
            booking.PaymentDueAt = PaymentConfirmation.Deadline(clock.UtcNow, clock.ToUtc(booking.Start), payments.CurrentValue.Deadline);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// After a change of an awaiting booking: confirms it when nothing is to be paid any more, otherwise moves a deadline after the new
    /// start to the start. The caller saves.
    /// </summary>
    private void AdjustConfirmation(ApplicationDbContext db, Booking booking)
    {
        if (!booking.IsAwaitingPayment)
        {
            return;
        }

        if (booking.Total <= 0)
        {
            booking.ConfirmedAt = clock.UtcNow;
            db.Confirmed.Add(PaymentSubject.Booking(booking.Id));
        }
        else if (clock.ToUtc(booking.Start) is var start && booking.PaymentDueAt > start)
        {
            booking.PaymentDueAt = start > clock.UtcNow ? start : clock.UtcNow;
        }
    }

    /// <summary>
    /// Cancels bookings still awaiting payment at their deadline, without acting user ("not paid in time"); wallet payments are refunded by
    /// <see cref="WalletRefundInterceptor"/>. Records each cancellation and emails the user. Returns the number of cancelled bookings.
    /// </summary>
    public async Task<int> ExpireUnpaidAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        List<Booking> expired;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            // Read without the write lock first; most minutes have nothing to do.
            if (!await db.Bookings.AnyAsync(b => b.CancelledAt == null && b.ConfirmedAt == null && b.PaymentDueAt <= now, ct))
            {
                return 0;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            expired = await db.Bookings
                .Include(b => b.Values)
                .Include(b => b.Attributes).Include(b => b.FieldValues)
                .AsSplitQuery()
                .Where(b => b.CancelledAt == null && b.ConfirmedAt == null && b.PaymentDueAt <= now)
                .ToListAsync(ct);
            foreach (var booking in expired)
            {
                booking.CancelledAt = now;
                booking.CancelledById = null;
                db.BookingChanges.Add(Entry(booking.Id, null, BookingChangeKind.Cancelled));
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        foreach (var booking in expired)
        {
            await RecordAsync(null, EventTypes.Bookings.PaymentExpired, booking, null, ct);
            await NotifyAsync(EmailTypes.BookingPaymentExpired, booking, null, ct);
        }

        return expired.Count;
    }

    /// <summary>Records "booking confirmed" and emails the user for each booking that <paramref name="confirmed"/> names.</summary>
    private async Task NotifyConfirmedAsync(IReadOnlyCollection<PaymentSubject> confirmed, ClaimsPrincipal? actor, string? actorId, CancellationToken ct)
    {
        foreach (var subject in confirmed.Where(s => s.BookingId is not null).Distinct())
        {
            Booking? booking;
            await using (var db = await dbFactory.CreateDbContextAsync(ct))
            {
                booking = await LoadAsync(db, subject.BookingId!.Value, ct);
            }

            if (booking is null)
            {
                continue;
            }

            await RecordConfirmedAsync(actor, booking, ct);
            await NotifyAsync(EmailTypes.BookingConfirmed, booking, actorId, ct);
        }
    }

    private Task RecordConfirmedAsync(ClaimsPrincipal? actor, Booking booking, CancellationToken ct) =>
        RecordAsync(actor, EventTypes.Bookings.Confirmed, booking, null, ct);

    /// <summary>Records "booking payment changed" with the new status, also for charges set or removed with a budget.</summary>
    private Task RecordPaymentAsync(ClaimsPrincipal actor, Booking booking, PaymentStatus status, CancellationToken ct) =>
        RecordAsync(actor, EventTypes.Bookings.PaymentChanged, booking, null,
            new Dictionary<string, string> { [EventDetailKeys.Payment] = status.ToString() }, ct);

    /// <summary>
    /// Cancels <paramref name="ids"/> for a blocked time in the caller's transaction, without deadline or permission checks, and adds
    /// history entries. The caller saves, commits and then calls <see cref="NotifyBlockedTimeCancellationsAsync"/>.
    /// </summary>
    internal async Task<List<Booking>> CancelForBlockedTimeAsync(ApplicationDbContext db, IReadOnlyCollection<int> ids, string actorId,
        CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var bookings = await db.Bookings
            .Include(b => b.Values)
            .Include(b => b.Attributes).Include(b => b.FieldValues)
            .AsSplitQuery()
            .Where(b => ids.Contains(b.Id))
            .ToListAsync(ct);
        foreach (var booking in bookings)
        {
            booking.CancelledAt = clock.UtcNow;
            booking.CancelledById = actorId;
            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Cancelled));
        }

        return bookings;
    }

    /// <summary>
    /// Brings the bookings of event <paramref name="eventId"/> in line with <paramref name="counts"/> (resource id to number of used
    /// instances) in the caller's transaction: kept bookings get the interval and no user (event bookings are for no user), surplus bookings are
    /// cancelled, missing ones are added with price 0 and without reminder. Each change gets a history entry; nothing is recorded or
    /// emailed. Returns the active bookings; the caller saves and commits.
    /// </summary>
    internal async Task<List<Booking>> SyncEventBookingsAsync(ApplicationDbContext db, int eventId, string? actorId,
        DateTime start, DateTime end, IReadOnlyDictionary<int, int> counts, CancellationToken ct, int? budgetId = null)
    {
        var existing = await db.Bookings
            .Include(b => b.Values)
            .Include(b => b.Attributes).Include(b => b.FieldValues)
            .AsSplitQuery()
            .Where(b => b.EventId == eventId && b.CancelledAt == null)
            .OrderBy(b => b.Id)
            .ToListAsync(ct);
        var active = new List<Booking>();
        foreach (var booking in existing)
        {
            var resourceId = booking.ResourceId;
            if (active.Count(b => b.ResourceId == resourceId) >= counts.GetValueOrDefault(resourceId))
            {
                booking.CancelledAt = clock.UtcNow;
                booking.CancelledById = actorId;
                db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Cancelled));
                continue;
            }

            active.Add(booking);
            if (booking.Start == start && booking.End == end && booking.UserId is null)
            {
                continue;
            }

            var before = BookingHistory.Snapshot(booking, localizer);
            if (booking.Start != start)
            {
                booking.ScheduledAt = clock.Now;
            }

            (booking.Start, booking.End, booking.UserId) = (start, end, null);
            booking.ChangedAt = clock.UtcNow;
            booking.ChangedById = actorId;
            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Changed,
                BookingHistory.Compare(before, BookingHistory.Snapshot(booking, localizer))));
        }

        var added = new List<Booking>();
        var names = await db.Resources.AsNoTracking().Where(r => counts.Keys.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var culture = CultureInfo.CurrentUICulture.Name;
        foreach (var (resourceId, count) in counts)
        {
            for (var i = active.Count(b => b.ResourceId == resourceId); i < count; i++)
            {
                added.Add(new Booking
                {
                    BookedById = actorId,
                    Start = start,
                    End = end,
                    CreatedAt = clock.UtcNow,
                    ConfirmedAt = clock.UtcNow,
                    ScheduledAt = clock.Now,
                    SendReminder = false,
                    Culture = LocalizationExtensions.SupportedCultures.Contains(culture) ? culture : LocalizationExtensions.DefaultCulture,
                    EventId = eventId,
                    ResourceId = resourceId,
                    ResourceName = names[resourceId].Name,
                    ResourceNameTranslations = Localized.NameSnapshot(names[resourceId]),
                    PricePerHour = 0,
                });
            }
        }

        if (added.Count > 0)
        {
            db.Bookings.AddRange(added);
            await db.SaveChangesAsync(ct);
            db.BookingChanges.AddRange(added.Select(b => Entry(b.Id, actorId, BookingChangeKind.Created)));
        }

        active.AddRange(added);
        await ChargeEventBookingsAsync(db, active, budgetId, actorId, ct);
        return active;
    }

    /// <summary>
    /// Prices and charges the active bookings of an event (spec budgets, "Charged bookings of events"): with a budget the regular price of
    /// the resource without options and a paid payment via the budget; without one price 0, and a not-paid entry where a charge ends.
    /// </summary>
    private async Task ChargeEventBookingsAsync(ApplicationDbContext db, List<Booking> active, int? budgetId, string actorId, CancellationToken ct)
    {
        var resourceIds = active.Select(b => b.ResourceId).Distinct().ToList();
        var rates = budgetId is null
            ? new Dictionary<int, PriceRates>()
            : await db.Resources.AsNoTracking().Where(r => resourceIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => PriceCalculator.Rates(r, []), ct);
        foreach (var booking in active)
        {
            var rate = rates.GetValueOrDefault(booking.ResourceId);
            (booking.PricePerHour, booking.PricePerDay) = budgetId is null ? (0m, 0m) : (rate.PerHour, rate.PerDay);
            if (booking.BudgetId == budgetId && (budgetId is null || booking.Total > 0))
            {
                continue;
            }

            // A new or other budget, no budget any more, or a total that dropped to 0.
            var charged = budgetId is not null && booking.Total > 0;
            if (charged || booking.BudgetId is not null)
            {
                db.Payments.Add(new Payment
                {
                    BookingId = booking.Id, Status = charged ? PaymentStatus.Paid : PaymentStatus.NotPaid, At = clock.UtcNow, ById = actorId,
                    BudgetId = charged ? budgetId : null,
                });
            }

            booking.BudgetId = charged ? budgetId : null;
        }
    }

    /// <summary>Records and emails the cancellations of <see cref="CancelForBlockedTimeAsync"/> after the commit.</summary>
    internal async Task NotifyBlockedTimeCancellationsAsync(ClaimsPrincipal actor, IEnumerable<Booking> bookings, BlockedTimeCause cause,
        CancellationToken ct)
    {
        var actorId = UserId(actor);
        foreach (var booking in bookings)
        {
            await RecordAsync(actor, EventTypes.Bookings.Cancelled, booking, null, ct);
            await NotifyAsync(EmailTypes.BookingCancelled, booking, actorId, cause, ct);
        }
    }

    /// <summary>
    /// Blocked times of <paramref name="resourceIds"/> that overlap [<paramref name="from"/>, <paramref name="to"/>) and block all
    /// instances, one entry per resource, and blocked members of these resources, one entry per member, by name and start. Shown on the
    /// booking page; a booking takes one instance, so a blocked time of some instances leaves the resource bookable and is left out.
    /// </summary>
    public async Task<List<BlockedTimeNotice>> GetBlockedTimesAsync(IReadOnlyCollection<int> resourceIds, DateTime from, DateTime to,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var ids = resourceIds.Distinct().ToList();
        var rows = await db.BlockedTimeResources.AsNoTracking()
            .Where(r => ids.Contains(r.ResourceId) || (r.Resource!.SetId != null && ids.Contains(r.Resource.SetId.Value)))
            .Join(db.BlockedTimes, r => r.BlockedTimeId, b => b.Id,
                (r, b) => new
                {
                    r.ResourceId, r.Resource!.SetId, r.Resource.Name, r.Resource.Translations, r.Resource.Instances, Blocked = r.Instances, b.Start,
                    b.End, b.Reason, b.EventId,
                })
            .Where(x => x.Start < to && (x.End == null || from < x.End))
            .ToListAsync(ct);
        var eventNames = await BlockedTimeQueries.EventNamesAsync(db, rows.Select(x => x.EventId), ct);
        return rows
            .Where(x => x.SetId is not null || BlockedTimeConflicts.Blocked(x.Blocked, x.Instances) == x.Instances)
            .Select(x => new BlockedTimeNotice(x.SetId ?? x.ResourceId, Localized.LocalName(x.Name, x.Translations), x.Start, x.End,
                x.EventId is { } e ? eventNames.GetValueOrDefault(e, x.Reason) : x.Reason, Member: x.SetId is not null))
            .OrderBy(n => n.Resource, StringComparer.CurrentCultureIgnoreCase).ThenBy(n => n.Start)
            .ToList();
    }

    /// <summary>
    /// Deletes a resource with <see cref="ResourceService.DeleteAsync"/>; its bookings go with it. Users of bookings that have not
    /// ended and are not cancelled get the cancellation email; each is recorded as cancelled.
    /// </summary>
    /// <param name="beforeDelete">Runs first in the deletion transaction; used by <c>EventService.DeleteResourceAsync</c>.</param>
    public async Task<ResourceResult> DeleteResourceAsync(ClaimsPrincipal actor, int resourceId,
        Func<ApplicationDbContext, Task>? beforeDelete = null, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        List<Booking> deleted = [];
        var result = await resources.DeleteAsync(actor, resourceId, async db =>
        {
            if (beforeDelete is not null)
            {
                await beforeDelete(db);
            }

            // Read in the deletion transaction, so the emails match what is deleted. Bookings of events go with the resource
            // without email; the event records the change.
            var now = clock.Now;
            deleted = await db.Bookings.AsNoTracking()
                .Include(b => b.Values)
                .Include(b => b.Attributes).Include(b => b.FieldValues)
                .AsSplitQuery()
                .Where(b => b.CancelledAt == null && b.End > now && b.EventId == null && b.ResourceId == resourceId)
                .ToListAsync(ct);
        }, ct);
        if (!result.Succeeded)
        {
            return result;
        }

        foreach (var booking in deleted)
        {
            await RecordAsync(actor, EventTypes.Bookings.Cancelled, booking, null, ct);
            await NotifyAsync(EmailTypes.BookingCancelled, booking, actorId, ct);
        }

        return result;
    }

    /// <summary>
    /// Details of a booking, or null unless <paramref name="actor"/> is the user it is for, the booking user,
    /// holds "book for others" or is an administrator.
    /// </summary>
    public async Task<BookingDetails?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        var who = await ActorAsync(UserId(actor), ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var booking = await db.Bookings.AsNoTracking()
            .Include(b => b.Values)
            .Include(b => b.Attributes).Include(b => b.FieldValues)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == id, ct);
        var userOf = booking is null ? null : await UserOfAsync(db, booking, ct);
        if (booking is null || !MaySee(who, userOf))
        {
            return null;
        }

        Sort(booking);
        var deadline = await DeadlineAsync(db, booking, ct);
        var history = await db.BookingChanges.AsNoTracking().Where(c => c.BookingId == id)
            .OrderByDescending(c => c.At).ThenByDescending(c => c.Id).ToListAsync(ct);
        var payment = booking.Total > 0 ? await PaymentQueries.LatestOfBookingAsync(db, id, ct) : null;
        var state = booking.Total > 0 ? PaymentRules.State(booking.Total, payment) : PaymentState.None;
        var refunded = await db.WalletTransactions.Where(t => t.BookingId == id && t.Kind == WalletTransactionKind.Refund).SumAsync(t => t.Amount, ct);
        var balance = booking.UserId is { } owner ? await WalletLedger.BalanceAsync(db, owner, ct) : 0m;
        var people = await PeopleAsync(db,
            [booking.UserId, booking.BookedById, booking.CancelledById, booking.ChangedById, payment?.ById, .. history.Select(c => c.ActorId)], ct);
        var now = clock.Now;
        var link = (await EventLinksAsync(db, [booking.EventId], ct)).GetValueOrDefault(booking.EventId ?? 0);
        // Bookings of an event cancelled below its minimum are cancelled without an acting user.
        var automatic = booking is { EventId: { } eventId, CancelledAt: not null, CancelledById: null }
            && await db.Events.AnyAsync(e => e.Id == eventId && e.CancelledAutomatically, ct);
        return new BookingDetails(
            booking,
            people.GetValueOrDefault(booking.UserId ?? ""),
            people.GetValueOrDefault(booking.BookedById ?? ""),
            people.GetValueOrDefault(booking.CancelledById ?? ""),
            people.GetValueOrDefault(booking.ChangedById ?? ""),
            booking.EventId is not null
                ? new BookingProblem(BookingProblemCode.BelongsToEvent)
                : BookingPolicy.CancelProblem(who, booking.UserId, booking.Start, booking.End, booking.IsCancelled, deadline, now),
            booking.EventId is null && BookingPolicy.ChangeProblem(who, booking.UserId, booking.End, booking.IsCancelled, now) is null
                && booking.UserId is not null,
            booking.EventId is null ? BookingPolicy.SelfCancelUntil(booking.Start, deadline) : null,
            history.Select(c => new BookingHistoryEntry(c.Id, c.At, people.GetValueOrDefault(c.ActorId ?? ""), c.Kind, c.Fields,
                (automatic || booking.ExpiredUnpaid) && c.ActorId is null && c.Kind == BookingChangeKind.Cancelled)).ToList(),
            link,
            await CompletionAsync(db, who, booking, userOf, ct),
            booking.Total > 0 || refunded > 0
                ? new BookingPayment(payment?.Status ?? PaymentStatus.NotPaid, payment?.At, people.GetValueOrDefault(payment?.ById ?? ""),
                    booking.BudgetId is { } budgetId ? (await BudgetCharges.NamesAsync(db, [budgetId], ct)).GetValueOrDefault(budgetId) : null,
                    state.Wallet, state.Manual, state.Open, who.IsStaff ? payment?.Details : null, refunded)
                : null,
            booking.Total > 0 && who.IsStaff && booking.BudgetId is null && !booking.ExpiredUnpaid,
            automatic)
        {
            WalletBalance = balance,
            CanPayFromWallet = PaymentProblem(booking) is null && state.Open > 0 && balance > 0 && booking.UserId is not null
                               && (booking.UserId == who.UserId || who.IsStaff),
            CanRefundToWallet = booking.IsCancelled && state.Manual > 0 && booking.BudgetId is null && booking.UserId is not null
                                && await MayManageWalletsAsync(who.UserId, ct),
        };
    }

    /// <summary>Bookings for <paramref name="actor"/> that have not ended, by start.</summary>
    public async Task<List<BookingSummary>> GetMineAsync(ClaimsPrincipal actor, bool includeCancelled, CancellationToken ct = default) =>
        await GetMineAsync(actor, includeCancelled, null, ct);

    /// <summary>As <see cref="GetMineAsync(ClaimsPrincipal, bool, CancellationToken)"/>, limited to bookings that start before <paramref name="until"/>.</summary>
    public async Task<List<BookingSummary>> GetMineAsync(ClaimsPrincipal actor, bool includeCancelled, DateTime? until, CancellationToken ct = default)
    {
        var me = UserId(actor);
        var now = clock.Now;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Bookings.AsNoTracking().Where(b => b.UserId == me && b.End > now);
        if (until is { } end)
        {
            query = query.Where(b => b.Start < end);
        }

        if (!includeCancelled)
        {
            query = query.Where(b => b.CancelledAt == null);
        }

        return await SummariesAsync(db, query.OrderBy(b => b.Start).ThenBy(b => b.Id), ct);
    }

    /// <summary>Active bookings of event <paramref name="eventId"/> that <paramref name="actor"/> may open, by resource.</summary>
    public async Task<List<BookingSummary>> GetEventBookingsAsync(ClaimsPrincipal actor, int eventId, CancellationToken ct = default)
    {
        var who = await ActorAsync(UserId(actor), ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (!who.MayViewAll && !who.MayComplete
            && !await db.Events.AnyAsync(e => e.Id == eventId && e.ResponsibleUserId == who.UserId, ct))
        {
            return [];
        }

        var query = db.Bookings.AsNoTracking().Where(b => b.EventId == eventId && b.CancelledAt == null);
        // Sorted by the name shown, which may be a translation.
        return (await SummariesAsync(db, query.OrderBy(b => b.Id), ct))
            .OrderBy(b => b.Resource, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// A page of all bookings matching <paramref name="filter"/>, by start; null unless <paramref name="actor"/> holds "view bookings"
    /// or is an administrator. Period: bookings that end after the start of <see cref="BookingFilter.From"/> and start before the end
    /// of <see cref="BookingFilter.To"/>. The search matches user name, email and full name of the user the booking is for, and the
    /// booking ID if the term is a number.
    /// </summary>
    public async Task<BookingPage?> GetAllAsync(ClaimsPrincipal actor, BookingFilter filter, int skip, int take, CancellationToken ct = default)
    {
        if (!(await ActorAsync(UserId(actor), ct)).MayViewAll)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Bookings.AsNoTracking();
        if (filter.From is { } fromDay)
        {
            var from = fromDay.Date;
            query = query.Where(b => b.End > from);
        }

        if (filter.To is { } to)
        {
            var end = to.Date.AddDays(1);
            query = query.Where(b => b.Start < end);
        }

        if (filter.ResourceId is { } resourceId)
        {
            query = query.Where(b => b.ResourceId == resourceId);
        }

        var bookingId = int.TryParse(filter.Search?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : (int?)null;
        var term = UserSearch.NormalizeTerm(filter.Search);
        if (term is not null || bookingId is not null)
        {
            var userIds = db.Users.Matching(term ?? "").Select(u => u.Id);
            query = query.Where(b => (bookingId != null && b.Id == bookingId)
                                     || (term != null && b.UserId != null && userIds.Contains(b.UserId)));
        }

        if (!filter.IncludeCancelled)
        {
            query = query.Where(b => b.CancelledAt == null);
        }

        if (filter.Payment is { } payment)
        {
            var paid = PaymentQueries.PaidBookingIds(db);
            query = query.Where(BookingPrice.HasTotal).Where(b => paid.Contains(b.Id) == (payment == PaymentStatus.Paid));
        }

        if (filter.PaidViaBudget)
        {
            query = query.Where(BookingPrice.HasTotal).Where(b => b.BudgetId != null);
        }

        if (filter.PaidFromWallet)
        {
            var fromWallet = PaymentQueries.WalletPaidBookingIds(db);
            query = query.Where(b => fromWallet.Contains(b.Id));
        }

        if (filter.AwaitingPayment)
        {
            query = query.Where(b => b.CancelledAt == null && b.ConfirmedAt == null && b.PaymentDueAt != null);
        }

        var total = await query.CountAsync(ct);
        var items = await SummariesAsync(db, query.OrderBy(b => b.Start).ThenBy(b => b.Id).Skip(skip).Take(take), ct);
        return new BookingPage(items, total);
    }

    private static async Task<List<BookingSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<Booking> query, CancellationToken ct)
    {
        var bookings = await query.ToListAsync(ct);
        var people = await PeopleAsync(db, bookings.SelectMany(b => new[] { b.UserId, b.BookedById }), ct);
        var links = await EventLinksAsync(db, bookings.Select(b => b.EventId), ct);
        var priced = bookings.Where(b => b.Total > 0).Select(b => b.Id).ToList();
        var payments = await PaymentQueries.LatestOfBookingsAsync(db, priced, ct);
        var budgets = await BudgetCharges.NamesAsync(db, bookings.Select(b => b.BudgetId), ct);
        return bookings
            .Select(b => new BookingSummary(b.Id, b.Start, b.End, BookingFormat.ResourceName(b),
                people.GetValueOrDefault(b.UserId ?? ""), people.GetValueOrDefault(b.BookedById ?? ""), b.IsCancelled, b.Total,
                links.GetValueOrDefault(b.EventId ?? 0),
                b.Total > 0 ? payments.GetValueOrDefault(b.Id)?.Status ?? PaymentStatus.NotPaid : null,
                b.Total > 0 && b.BudgetId is { } budgetId ? budgets.GetValueOrDefault(budgetId) : null)
            {
                Open = b.Total > 0 ? PaymentRules.State(b.Total, payments.GetValueOrDefault(b.Id)).Open : 0m,
                AwaitingUntil = b.IsAwaitingPayment ? b.PaymentDueAt : null,
                ExpiredUnpaid = b.ExpiredUnpaid,
            })
            .ToList();
    }

    /// <summary>
    /// Resources <paramref name="actor"/> may book for <paramref name="forUserId"/> (default: the actor), by the same access rules as
    /// <see cref="BookingRules.Check"/>: for oneself with "book resources" and booking access; for another user with "book for others"
    /// and the user's booking access, or every resource with "book without access". Sorted by group (no group last), then name.
    /// </summary>
    public async Task<List<BookableResource>> GetBookableResourcesAsync(ClaimsPrincipal actor, string? forUserId = null,
        CancellationToken ct = default)
    {
        var parties = await PartiesAsync(actor, forUserId, ct);
        if (parties is null)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Resources.AsNoTracking().Bookable().ToListAsync(ct);
        return list
            .Where(r => parties.OverrideAccess || BookingRules.HasAccess(r, parties.Target))
            .OrderBy(r => r.Group is null)
            .ThenBy(r => r.Group?.LocalName(), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.LocalName(), StringComparer.CurrentCultureIgnoreCase)
            .Select(r => new BookableResource(r.Id, r.LocalName(), r.GroupId, r.Group?.LocalName(), r.SlotMinutes))
            .ToList();
    }

    /// <summary>
    /// A resource for the booking form with the option values usable for <paramref name="forUserId"/> (default: the actor), by the
    /// rules of <see cref="BookingRules.Check"/>. Null if it is missing or not listed by <see cref="GetBookableResourcesAsync"/>,
    /// unless <paramref name="keepIfBooked"/> (a resource already on a booking being changed).
    /// </summary>
    public async Task<Resource?> GetFormResourceAsync(ClaimsPrincipal actor, int id, string? forUserId = null, bool keepIfBooked = false,
        CancellationToken ct = default)
    {
        var parties = await PartiesAsync(actor, forUserId, ct);
        var resource = await resources.GetAsync(id, ct);
        if (resource is null || parties is null
            || !(keepIfBooked || parties.OverrideAccess || BookingRules.HasAccess(resource, parties.Target)))
        {
            return null;
        }

        if (!parties.OverrideAccess)
        {
            foreach (var option in resource.Options.Select(a => a.Option).OfType<ResourceOption>())
            {
                option.Values.RemoveAll(v => !BookingRules.MayUse(v, parties.Target));
            }
        }

        return resource;
    }

    /// <param name="Target">The user the booking is for.</param>
    /// <param name="OverrideAccess">"Book without access" applies: booking access and value roles of the target are ignored.</param>
    private sealed record FormParties(BookingParty Target, bool OverrideAccess, RuleOverrides Overrides);

    /// <summary>
    /// Active users <paramref name="actor"/> may book for (see <see cref="UserSearch"/>); empty unless the actor holds "book for others"
    /// or is an administrator. Whether a resource is bookable for the chosen user is checked as usual.
    /// </summary>
    public async Task<List<BookingPerson>> SearchBookingUsersAsync(ClaimsPrincipal actor, string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized
            || await resources.GetPartyAsync(UserId(actor), ct) is not { } booker
            || !(booker.IsAdministrator || booker.MayBookForOthers))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await UserSearch.ActivePeopleAsync(db, normalized, ct);
    }

    /// <summary>The signed-in user as <see cref="BookingPerson"/>, for "For me" in the "Book for" field.</summary>
    public async Task<BookingPerson?> GetSelfAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await UserSearch.PersonAsync(db, UserId(actor), ct);
    }

    /// <summary>Rules <paramref name="actor"/> may override when booking (see <see cref="RuleOverrides"/>).</summary>
    public async Task<RuleOverrides> GetOverridesAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        var booker = await resources.GetPartyAsync(UserId(actor), ct);
        return new RuleOverrides(booker.IgnoresBuffers, booker.IgnoresMinimumDuration, booker.IgnoresBookingHorizon);
    }

    /// <summary>Null if <paramref name="actor"/> may not book for <paramref name="forUserId"/> at all.</summary>
    private async Task<FormParties?> PartiesAsync(ClaimsPrincipal actor, string? forUserId, CancellationToken ct)
    {
        var actorId = UserId(actor);
        var booker = await resources.GetPartyAsync(actorId, ct);
        var overrides = new RuleOverrides(booker.IgnoresBuffers, booker.IgnoresMinimumDuration, booker.IgnoresBookingHorizon);
        if (forUserId is null || forUserId == actorId)
        {
            return booker.IsAdministrator || booker.MayBookSelf ? new(booker, false, overrides) : null;
        }

        if (!(booker.IsAdministrator || booker.MayBookForOthers))
        {
            return null;
        }

        return new(await resources.GetPartyAsync(forUserId, ct), booker.IsAdministrator || booker.MayBookWithoutAccess, overrides);
    }

    /// <summary>
    /// Free start times per local day from <paramref name="from"/> to <paramref name="to"/> (inclusive) for a booking by
    /// <paramref name="actor"/> for <paramref name="forUserId"/> (default: the actor) with <paramref name="durationMinutes"/>
    /// (see <see cref="BookingSlots"/>), using that user's schedules. <paramref name="candidateIds"/>: one id for a single resource,
    /// several for "any of a group". Candidates that may not be booked for the user are dropped; without candidates there is no start.
    /// <paramref name="ruleValueId"/>: the selected option value with booking rules (see <see cref="BookingRules.Effective"/>).
    /// </summary>
    public async Task<Dictionary<DateTime, List<DateTime>>> GetFreeStartsAsync(ClaimsPrincipal actor,
        IReadOnlyCollection<int> candidateIds, int durationMinutes, DateTime from, DateTime to, string? forUserId = null,
        int? ruleValueId = null, CancellationToken ct = default)
    {
        var rangeStart = from.Date;
        var slots = await SlotItemAsync(actor, forUserId, candidateIds, rangeStart, to.Date.AddDays(1).AddMinutes(durationMinutes),
            ruleValueId, ct);
        var result = new Dictionary<DateTime, List<DateTime>>();
        var now = clock.Now;
        for (var day = rangeStart; day <= to.Date; day = day.AddDays(1))
        {
            result[day] = slots is null ? [] : BookingSlots.FreeStarts(day, durationMinutes, slots, now);
        }

        return result;
    }

    /// <summary>
    /// The resources among <paramref name="candidateIds"/> that <paramref name="actor"/> can book for <paramref name="forUserId"/>
    /// (default: the actor) from <paramref name="start"/> to <paramref name="end"/>, sorted by name.
    /// </summary>
    public async Task<List<Resource>> GetFreeResourcesAsync(ClaimsPrincipal actor, IReadOnlyCollection<int> candidateIds, DateTime start,
        DateTime end, string? forUserId = null, int? ruleValueId = null, CancellationToken ct = default)
    {
        var slots = await SlotItemAsync(actor, forUserId, candidateIds, start.Date, end, ruleValueId, ct);
        return slots is null
            ? []
            : BookingSlots.FreeCandidates(slots, start, end, clock.Now).OrderBy(r => r.LocalName(), StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// Candidates with the schedules of the user the booking is for and the bookings from <paramref name="rangeStart"/> to
    /// <paramref name="rangeEnd"/>; null if the actor may not book for that user.
    /// </summary>
    private async Task<SlotItem?> SlotItemAsync(ClaimsPrincipal actor, string? forUserId, IReadOnlyCollection<int> candidateIds,
        DateTime rangeStart, DateTime rangeEnd, int? ruleValueId, CancellationToken ct)
    {
        if (await PartiesAsync(actor, forUserId, ct) is not { } parties)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var candidates = new List<SlotResource>();
        foreach (var id in candidateIds.Distinct())
        {
            if (await SlotResourceAsync(db, parties, id, rangeStart, rangeEnd, ct) is { } slot)
            {
                candidates.Add(slot);
            }
        }

        var ruleValue = ruleValueId is { } valueId
            ? candidates.SelectMany(c => BookingRules.SelectedValues(c.Resource, [valueId])).FirstOrDefault(v => v.HasBookingRules)
            : null;
        return new SlotItem(candidates, ruleValue);
    }

    /// <summary>The resource with the target's schedules and the bookings, or null if it is missing or may not be booked for the target.</summary>
    private async Task<SlotResource?> SlotResourceAsync(ApplicationDbContext db, FormParties parties, int id, DateTime rangeStart,
        DateTime rangeEnd, CancellationToken ct)
    {
        if (await resources.GetAsync(id, ct) is not { } resource || !(parties.OverrideAccess || BookingRules.HasAccess(resource, parties.Target)))
        {
            return null;
        }

        var schedules = new List<OpeningHoursSchedule>();
        foreach (var scheduleId in BookingRules.ApplicableScheduleIds(resource, parties.Target))
        {
            if (await openingHours.GetAsync(scheduleId, ct) is { } schedule)
            {
                schedules.Add(schedule);
            }
        }

        // Bookings whose buffers reach the range count too.
        var margin = Math.Max(resource.BufferBeforeMinutes, resource.BufferAfterMinutes);
        var (from, to) = (rangeStart.AddMinutes(-margin), rangeEnd.AddMinutes(margin));
        var booked = await db.Bookings
            .Where(b => b.ResourceId == id && b.CancelledAt == null && b.Start < to && from < b.End)
            .Select(b => new BookedInterval(b.Start, b.End))
            .ToListAsync(ct);
        booked.AddRange(BlockedTimeQueries.Intervals(
            await BlockedTimeQueries.OverlappingAsync(db, id, rangeStart, rangeEnd, excludeId: null, ct), id, resource.Instances));
        return new SlotResource(resource, schedules, booked, parties.Overrides);
    }

    /// <summary>Booking <paramref name="id"/> if <paramref name="actor"/> may change it, otherwise the reason.</summary>
    private async Task<(Booking? Booking, BookingProblem? Problem)> ChangeableAsync(ClaimsPrincipal actor, int id, CancellationToken ct)
    {
        var who = await ActorAsync(UserId(actor), ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct);
        if (booking is null || !await MaySeeAsync(db, who, booking, ct))
        {
            return (null, new(BookingProblemCode.BookingNotFound));
        }

        if (booking.EventId is not null)
        {
            return (null, new(BookingProblemCode.BelongsToEvent));
        }

        if (BookingPolicy.ChangeProblem(who, booking.UserId, booking.End, booking.IsCancelled, clock.Now) is { } problem)
        {
            return (null, problem);
        }

        return booking.UserId is null ? (null, new(BookingProblemCode.UserNotFound)) : (booking, null);
    }

    /// <summary>
    /// Every check except conflicts: resources, note, start, attributes and resource rules per resource.
    /// <paramref name="unchangedStart"/>: the stored start of a changed booking, which may lie in the past.
    /// </summary>
    private async Task<bool> IsDeactivatedAsync(string userId, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AnyAsync(u => u.Id == userId && u.IsDeactivated, ct);
    }

    private async Task<Plan> PlanAsync(string actorId, BookingRequest request, DateTime? unchangedStart, CancellationToken ct)
    {
        var problems = new List<BookingProblem>();
        var warnings = new List<BookingProblem>();
        if (request.Note is { Length: > Booking.NoteMaxLength })
        {
            problems.Add(new(BookingProblemCode.NoteTooLong, Field: BookingFields.Note, Count: Booking.NoteMaxLength));
        }

        problems.AddRange(BookingAttributeRules.Check(Attributes, request.Attributes ?? new Dictionary<string, string?>()));

        if (unchangedStart is null && request.UserId != actorId && await IsDeactivatedAsync(request.UserId, ct))
        {
            // New bookings for others only for active accounts; existing bookings of deactivated accounts stay changeable.
            problems.Add(new(BookingProblemCode.UserDeactivated));
        }

        var resource = await resources.GetAsync(request.ResourceId, ct);
        if (resource is null)
        {
            problems.Add(new(BookingProblemCode.ResourceNotFound, Field: BookingFields.Resource));
            return new Plan(null, [], problems, warnings, false, []);
        }

        var issues = await resources.CheckBookingAsync(actorId, request.UserId, resource.Id, request.Start, request.End, request.ValueIds, ct);
        foreach (var issue in issues ?? [])
        {
            if (issue.Violation == BookingViolation.UserNotFound)
            {
                problems.Add(new(BookingProblemCode.UserNotFound));
            }
            else
            {
                (issue.Warning ? warnings : problems).Add(new(BookingProblemCode.ResourceRule, resource.LocalName(), issue, BookingFields.Resource));
            }
        }

        if (request.Start != unchangedStart && StartsInPast(request.Start, resource.SlotMinutes))
        {
            problems.Add(new(BookingProblemCode.StartInPast, Field: BookingFields.Interval));
        }

        BookingParty? actor = null;
        if (request.Start != unchangedStart && resource.LatestStart(clock.Now) is { } latest && request.Start > latest)
        {
            actor = await resources.GetPartyAsync(actorId, ct);
            (actor.IgnoresBookingHorizon ? warnings : problems).Add(new(BookingProblemCode.BeyondHorizon, resource.LocalName(),
                Field: BookingFields.Interval, From: latest, Count: resource.BookingHorizonMinutes));
        }

        var fields = BookingFieldRules.For(resource, BookingFieldPhase.Booking);
        problems.AddRange(BookingFieldRules.Check(fields, request.Fields));
        var ignoresBuffers = (resource.BufferBeforeMinutes > 0 || resource.BufferAfterMinutes > 0)
            && (actor ?? await resources.GetPartyAsync(actorId, ct)).IgnoresBuffers;
        return new Plan(resource, BookingRules.SelectedValues(resource, request.ValueIds), problems, warnings, ignoresBuffers, fields);
    }

    /// <summary>
    /// True if the slot that begins at <paramref name="start"/> has already ended. The running slot may still be booked, so a use that
    /// has just begun can be recorded.
    /// </summary>
    private bool StartsInPast(DateTime start, int slotMinutes) => start.AddMinutes(slotMinutes) <= clock.Now;

    /// <summary>
    /// A problem if every instance of the resource is taken at some moment of the interval by bookings and blocked times.
    /// With <paramref name="unblocked"/>, the resource is checked against bookings only, without buffers. A blocked time among the conflicting
    /// intervals gives <see cref="BookingProblemCode.Blocked"/> with its period and reason.
    /// </summary>
    private static async Task<List<BookingProblem>> ConflictsAsync(ApplicationDbContext db, Plan plan, DateTime start, DateTime end,
        int? excludeId, bool unblocked, CancellationToken ct)
    {
        var problems = new List<BookingProblem>();
        if (end <= start || plan.Resource is not { } resource)
        {
            return problems;
        }

        // Bookings whose buffers reach the interval count too.
        var margin = Math.Max(resource.BufferBeforeMinutes, resource.BufferAfterMinutes);
        var (from, to) = (start.AddMinutes(-margin), end.AddMinutes(margin));
        var existing = await db.Bookings
            .Where(b => b.ResourceId == resource.Id && b.CancelledAt == null && b.Id != excludeId && b.Start < to && from < b.End)
            .Select(b => new BookedInterval(b.Start, b.End) { EventId = b.EventId })
            .ToListAsync(ct);
        var blocked = unblocked
            ? []
            : await BlockedTimeQueries.OverlappingAsync(db, resource.Id, start, end, excludeId: null, ct);
        existing.AddRange(BlockedTimeQueries.Intervals(blocked, resource.Id, resource.Instances));
        var conflicting = BookingConflicts.Check(resource.Instances, start, end, existing);
        if (conflicting.FirstOrDefault(c => c.BlockedTimeId is not null) is { BlockedTimeId: { } blockedId })
        {
            var block = blocked.First(b => b.Id == blockedId);
            var reasons = await BlockedTimeQueries.ReasonsAsync(db, [block], ct);
            problems.Add(new(block.End is null ? BookingProblemCode.BlockedOpenEnd : BookingProblemCode.Blocked, resource.LocalName(),
                Field: BookingFields.Interval, From: block.Start, To: block.End, Reason: reasons[block.Id]));
        }
        else if (conflicting.FirstOrDefault(c => c.EventId is not null) is { EventId: { } eventId })
        {
            var ev = await db.Events.AsNoTracking().FirstAsync(e => e.Id == eventId, ct);
            problems.Add(new(BookingProblemCode.UsedByEvent, resource.LocalName(), Field: BookingFields.Interval, From: ev.Start, To: ev.End,
                Reason: ev.LocalName()));
        }
        else if (conflicting.Count > 0)
        {
            problems.Add(new(BookingProblemCode.Conflict, resource.LocalName(), Field: BookingFields.Interval,
                From: conflicting.Min(c => c.Start), To: conflicting.Max(c => c.End)));
        }
        else if (!unblocked && BookingConflicts.CheckBuffers(resource.Instances, resource.BufferBeforeMinutes, resource.BufferAfterMinutes,
                     start, end, existing) is { Count: > 0 } buffered)
        {
            var (first, last) = (buffered.Min(c => c.Start), buffered.Max(c => c.End));
            // Ends before the conflicting bookings: their buffer before is hit, otherwise their buffer after.
            var before = end <= first;
            var problem = new BookingProblem(BookingProblemCode.BufferConflict, resource.LocalName(), Field: BookingFields.Interval,
                From: first, To: last,
                Until: before ? null : last.AddMinutes(resource.BufferAfterMinutes),
                BufferFrom: before ? first.AddMinutes(-resource.BufferBeforeMinutes) : null);
            (plan.IgnoresBuffers ? plan.Warnings : problems).Add(problem);
        }

        return problems;
    }

    /// <summary>
    /// True if <paramref name="current"/> is not checked against blocked times and buffers: a kept booking inside a blocked time or
    /// a buffer set later stays changeable as long as its interval and resource stay the same.
    /// </summary>
    private static bool Unblocked(Booking current, BookingRequest request) =>
        current.Start == request.Start && current.End == request.End && current.ResourceId == request.ResourceId;

    private static List<BookingValue> Values(Plan plan) => plan.Values
        .Select(v => (Value: v, Option: plan.Resource!.Options.Select(a => a.Option).First(o => o?.Id == v.OptionId)!))
        .Select(x => new BookingValue
        {
            ValueId = x.Value.Id,
            OptionName = x.Option.ShownName,
            OptionNameTranslations = Localized.NameSnapshot(x.Option),
            ValueName = x.Value.Name,
            ValueNameTranslations = Localized.NameSnapshot(x.Value),
            Price = x.Value.Price,
            PriceUnit = x.Value.PriceUnit,
            PriceMode = x.Value.PriceMode,
        })
        .ToList();

    /// <summary>Applies a checked change to a tracked booking. A new start makes the reminder due again.</summary>
    private void Apply(Booking booking, BookingRequest request, Plan plan, string actorId)
    {
        if (booking.Start != request.Start)
        {
            // The reminder is due again for the new start, under the same rules as for a new booking.
            booking.ScheduledAt = clock.Now;
            booking.ReminderSentAt = null;
        }

        booking.Start = request.Start;
        booking.End = request.End;

        booking.ResourceId = plan.Resource!.Id;
        booking.ResourceName = plan.Resource.Name;
        booking.ResourceNameTranslations = Localized.NameSnapshot(plan.Resource);
        (booking.PricePerHour, booking.PricePerDay) = PriceCalculator.Rates(plan.Resource, plan.Values);
        booking.Values.Clear();
        booking.Values.AddRange(Values(plan));

        booking.Note = BookingAttributeRules.Clean(request.Note);

        var attributes = BookingAttributeRules.Resolve(Attributes, request.Attributes ?? new Dictionary<string, string?>(),
            CultureInfo.GetCultureInfo(booking.Culture));
        SyncAttributes(booking, attributes);
        // Answers to fields that were deleted stay; answers to fields that no longer apply to the resources go.
        var applicable = plan.Fields.Select(f => f.Id).ToHashSet();
        booking.FieldValues.RemoveAll(v => v.Phase == BookingFieldPhase.Booking && v.FieldId is { } id && !applicable.Contains(id));
        BookingFieldRules.Apply(booking.FieldValues, plan.Fields, BookingFieldRules.Resolve(plan.Fields, request.Fields, BookingFieldGiver.User, actorId),
            BookingFieldPhase.Booking, BookingFieldGiver.User);
        booking.SendReminder = request.SendReminder;
        booking.BudgetId = request.BudgetId;
        booking.BudgetPurpose = request.BudgetId is null ? null : BudgetRules.CleanPurpose(request.BudgetPurpose);

        booking.ChangedAt = clock.UtcNow;
        booking.ChangedById = actorId;
    }

    /// <summary>Updates rows in place (composite key); true if a value changed.</summary>
    private static bool SyncAttributes(Booking booking, List<BookingAttributeValue> values)
    {
        var changed = false;
        foreach (var stale in booking.Attributes.Where(a => values.All(v => v.Key != a.Key)).ToList())
        {
            booking.Attributes.Remove(stale);
            changed = true;
        }

        foreach (var value in values)
        {
            var existing = booking.Attributes.FirstOrDefault(a => a.Key == value.Key);
            if (existing is null)
            {
                booking.Attributes.Add(value);
                changed = true;
            }
            else if (existing.Value != value.Value)
            {
                (existing.Label, existing.Type, existing.Value, existing.ValueLabel) = (value.Label, value.Type, value.Value, value.ValueLabel);
                changed = true;
            }

            existing?.Position = value.Position;
        }

        return changed;
    }

    private static Task<Booking?> LoadAsync(ApplicationDbContext db, int id, CancellationToken ct) =>
        db.Bookings
            .Include(b => b.Values)
            .Include(b => b.Attributes).Include(b => b.FieldValues)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

    /// <summary>Cancellation deadline of the booked resource; null if it has none or was deleted meanwhile.</summary>
    private static async Task<int?> DeadlineAsync(ApplicationDbContext db, Booking booking, CancellationToken ct) =>
        // The deadline may come from the group, which loads only with the entity (a projection skips includes).
        (await db.Resources.AsNoTracking().FirstOrDefaultAsync(r => r.Id == booking.ResourceId, ct))?.CancellationDeadlineMinutes;

    private static async Task<Dictionary<int, EventLink>> EventLinksAsync(ApplicationDbContext db, IEnumerable<int?> ids, CancellationToken ct)
    {
        var list = ids.OfType<int>().Distinct().ToList();
        return list.Count == 0
            ? []
            : await db.Events.AsNoTracking().Where(e => list.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => new EventLink(e.Id, e.LocalName()), ct);
    }

    /// <summary>
    /// Budgets the booking's user may choose as payment for a booking from <paramref name="start"/> to <paramref name="end"/> with
    /// <paramref name="total"/>; for a change of booking <paramref name="bookingId"/> without its own amount and with its current budget.
    /// Empty for a total of 0.
    /// </summary>
    public async Task<List<PaymentBudget>> GetPaymentBudgetsAsync(string userId, DateTime start, DateTime end, decimal total, int? bookingId = null,
        CancellationToken ct = default)
    {
        if (total <= 0)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = DateOnly.FromDateTime(clock.Now);
        var available = await BudgetCharges.AvailableAsync(db, userId, BudgetSpan.Of(start, end), today, ct, bookingId);
        var result = available.Select(a => new PaymentBudget(a.Budget.Id, a.Budget.Name, a.Balance.Remaining,
            BudgetRules.Fits(a.Budget, a.Balance, total), a.Budget.PurposeMode)).ToList();
        if (bookingId is { } id && await db.Bookings.AsNoTracking().Where(b => b.Id == id).Select(b => b.BudgetId).FirstOrDefaultAsync(ct) is { } current
            && result.All(p => p.Id != current))
        {
            // The current budget stays visible in the edit form even if it is no longer available; it cannot be chosen again.
            var budget = await db.Budgets.AsNoTracking().Where(p => p.Id == current).Select(p => new { p.Name, p.PurposeMode }).FirstOrDefaultAsync(ct);
            var balance = (await BudgetCharges.BalancesAsync(db, [current], ct, excludeBookingId: id)).GetValueOrDefault(current);
            result.Add(new PaymentBudget(current, budget?.Name ?? "", balance?.Remaining ?? 0m, false,
                budget?.PurposeMode ?? BudgetPurposeMode.Required));
        }

        return result;
    }

    /// <summary>
    /// Problems of the requested budget charge: purpose, a total above 0, availability and budget (checked against the balance without
    /// <paramref name="current"/>). A budget kept on a changed booking needs only to lie in its period and, if the amount grew, the budget.
    /// </summary>
    private async Task<List<BookingProblem>> BudgetProblemsAsync(ApplicationDbContext db, BookingRequest request, decimal total, Booking? current,
        CancellationToken ct)
    {
        if (request.BudgetId is not { } budgetId)
        {
            return [];
        }

        var kept = current?.BudgetId == budgetId ? current!.Total : (decimal?)null;
        return await BudgetCharges.ProblemsAsync(db, budgetId, request.BudgetPurpose, true, request.UserId, request.Start,
            request.End, DateOnly.FromDateTime(clock.Now), total, ct, kept, excludeBookingId: current?.Id);
    }

    /// <summary>
    /// History changes and payment entries for a changed charge: a new or other budget writes a paid entry via that budget, removing
    /// the budget writes a not-paid entry.
    /// </summary>
    private async Task<List<BookingFieldChange>> ChargeChangesAsync(ApplicationDbContext db, Booking booking, int? oldBudget, string? oldPurpose,
        string actorId, CancellationToken ct)
    {
        var changes = new List<BookingFieldChange>();
        if (oldBudget != booking.BudgetId)
        {
            var names = await BudgetCharges.NamesAsync(db, [oldBudget, booking.BudgetId], ct);
            changes.Add(new BookingFieldChange(BookingFields.Budget,
                oldBudget is { } o ? [names.GetValueOrDefault(o) ?? ""] : [], booking.BudgetId is { } n ? [names.GetValueOrDefault(n) ?? ""] : []));
            db.Payments.Add(booking.BudgetId is { } budgetId
                ? new Payment { BookingId = booking.Id, Status = PaymentStatus.Paid, At = clock.UtcNow, ById = actorId, BudgetId = budgetId }
                : new Payment { BookingId = booking.Id, Status = PaymentStatus.NotPaid, At = clock.UtcNow, ById = actorId });
        }

        if (oldPurpose != booking.BudgetPurpose)
        {
            changes.Add(new BookingFieldChange(BookingFields.BudgetPurpose, FieldHistoryLines(oldPurpose), FieldHistoryLines(booking.BudgetPurpose)));
        }

        return changes;
    }

    private static List<string> FieldHistoryLines(string? text) => text is null ? [] : [text];

    private static async Task<Dictionary<string, BookingPerson>> PeopleAsync(ApplicationDbContext db, IEnumerable<string?> ids,
        CancellationToken ct)
    {
        var list = ids.OfType<string>().Distinct().ToList();
        return await db.Users.AsNoTracking()
            .Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), ct);
    }

    private async Task<BookingActor> ActorAsync(string userId, CancellationToken ct)
    {
        var admin = await permissions.IsAdministratorAsync(userId, ct);
        return new BookingActor(userId, admin,
            admin || await permissions.HasPermissionAsync(userId, Permissions.BookForOthers, ct),
            admin || await permissions.HasPermissionAsync(userId, Permissions.ViewBookings, ct),
            admin || await permissions.HasPermissionAsync(userId, Permissions.CompleteBookings, ct));
    }

    /// <summary>
    /// The user the booking is for (see <see cref="UserOfAsync"/>), holders of "view bookings" or "complete bookings" and administrators.
    /// </summary>
    private static bool MaySee(BookingActor actor, string? userId) =>
        actor.MayViewAll || actor.MayComplete || (userId is not null && userId == actor.UserId);

    /// <summary><see cref="MaySee"/>; looks up the user the booking is for only when the permissions do not decide.</summary>
    private static async Task<bool> MaySeeAsync(ApplicationDbContext db, BookingActor actor, Booking booking, CancellationToken ct) =>
        actor.MayViewAll || actor.MayComplete || MaySee(actor, await UserOfAsync(db, booking, ct));

    /// <summary>
    /// The user the booking is for; for bookings of events, which are for no user, the event's responsible user, who opens them and gives
    /// the feedback for the user.
    /// </summary>
    private static async Task<string?> UserOfAsync(ApplicationDbContext db, Booking booking, CancellationToken ct) =>
        booking.EventId is { } eventId
            ? await db.Events.Where(e => e.Id == eventId).Select(e => e.ResponsibleUserId).FirstOrDefaultAsync(ct)
            : booking.UserId;

    private BookingChange Entry(int bookingId, string? actorId, BookingChangeKind kind, List<BookingFieldChange>? fields = null) =>
        new() { BookingId = bookingId, At = clock.UtcNow, ActorId = actorId, Kind = kind, Fields = fields ?? [] };

    private static void Sort(Booking booking)
    {
        booking.Values.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.OptionName, b.OptionName));

        booking.Attributes.Sort((a, b) => a.Position.CompareTo(b.Position));
        booking.FieldValues.Sort((a, b) => (a.Phase, a.Position, a.GivenBy).CompareTo((b.Phase, b.Position, b.GivenBy)));
    }

    /// <summary>
    /// Emails <paramref name="type"/> to the user the booking is for. Never throws except on cancellation; errors are logged, a failed send
    /// is recorded by the email service.
    /// </summary>
    private async Task NotifyAsync(string type, Booking booking, string? actorId, CancellationToken ct) =>
        await NotifyAsync(type, booking, actorId, blockedTime: null, ct);

    /// <param name="actorId">Null for the system.</param>
    private async Task NotifyAsync(string type, Booking booking, string? actorId, BlockedTimeCause? blockedTime, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var recipient = booking.UserId is null ? null : await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == booking.UserId, ct);
        if (recipient is null)
        {
            return;
        }

        string? actedBy = null;
        if (actorId is not null && actorId != recipient.Id)
        {
            actedBy = (await PeopleAsync(db, [actorId], ct)).GetValueOrDefault(actorId)?.Display;
        }

        Sort(booking);
        var due = booking.IsAwaitingPayment
            ? new PaymentDue(clock.ToLocal(booking.PaymentDueAt!.Value),
                (await PaymentLedger.StateAsync(db, PaymentSubject.Booking(booking.Id), booking.Total, ct)).Open)
            : null;
        try
        {
            await emails.SendAsync(type, booking, recipient, actedBy, blockedTime, ct, due);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The booking is already saved; a notification problem must not look like a failed operation.
            logger.LogError(ex, "Could not send {Type} email for booking {BookingId}.", type, booking.Id);
        }
    }

    private Task RecordAsync(ClaimsPrincipal? actor, string type, Booking booking, List<string>? fields, CancellationToken ct) =>
        RecordAsync(actor, type, booking, fields, null, ct);

    /// <param name="actor">Null for the system.</param>
    private async Task RecordAsync(ClaimsPrincipal? actor, string type, Booking booking, List<string>? fields,
        IReadOnlyDictionary<string, string>? extra, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = booking.UserId is null ? null : (await PeopleAsync(db, [booking.UserId], ct)).GetValueOrDefault(booking.UserId);
        // Without a user (event bookings without a responsible user) no name is recorded; an empty name means "deleted user".
        var details = new Dictionary<string, string> { [EventDetailKeys.Interval] = BookingFormat.InvariantInterval(booking.Start, booking.End) };
        if (user is not null)
        {
            details[EventDetailKeys.UserName] = user.UserName ?? "";
            details[EventDetailKeys.UserId] = booking.UserId!;
        }
        if (fields is not null)
        {
            details[EventDetailKeys.Fields] = string.Join(", ", fields);
        }

        foreach (var (key, value) in extra ?? new Dictionary<string, string>())
        {
            details[key] = value;
        }

        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Bookings, type, actor is null ? null : EventActor.From(actor),
            new EventSubject(SubjectTypes.Booking, booking.Id.ToString(CultureInfo.InvariantCulture), booking.ResourceName),
            details), ct);
    }

    private static string UserId(ClaimsPrincipal actor) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("The actor has no user id.");
}
