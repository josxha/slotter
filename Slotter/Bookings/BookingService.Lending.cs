using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Localization;
using Slotter.Payments;
using Slotter.History;
using Slotter.Wallets;

namespace Slotter.Bookings;

/// <summary>How an extension of a loan is paid (spec lending, "Payment of an extension").</summary>
public enum ExtensionPaymentKind
{
    /// <summary>The wallet of the loan's user covers the whole added amount.</summary>
    Wallet,

    /// <summary>The budget the loan is charged to covers the whole added amount.</summary>
    Budget,

    /// <summary>Staff record a manual payment; with <see cref="ExtensionPayment.UseWallet"/> the wallet balance pays first.</summary>
    Manual,
}

/// <param name="Details">Payment details of a manual payment.</param>
public sealed record ExtensionPayment(ExtensionPaymentKind Kind, string? Details = null, bool UseWallet = false);

/// <summary>Input of a loan without a resource. Times are local; <see cref="Price"/> null means free.</summary>
public sealed record LoanRequest(string UserId, DateTime Start, DateTime End, IReadOnlyList<string> Devices, decimal? Price = null, string? Note = null);

/// <summary>A loan on the loans page.</summary>
public sealed record LoanSummary(int Id, BookingPerson? User, string Resource, IReadOnlyList<string> Devices, DateTime Start, DateTime End, LoanState State);

/// <summary>Loans: hand-over, extension, loans without a resource and the loans page (spec lending).</summary>
public sealed partial class BookingService
{
    /// <summary>Null for a booking that is not a loan, otherwise whether it was handed over.</summary>
    private static bool? LoanHandedOver(Booking booking) => booking.IsLoan ? booking.HandedOverAt is not null : null;

    /// <summary>Sets the devices; a loan without a resource is named after them in lists, emails and the event log.</summary>
    private static void SetDevices(Booking booking, List<string> devices)
    {
        booking.Devices = devices;
        if (booking.ResourceId is null)
        {
            booking.ResourceName = LoanRules.NameOf(devices);
        }
    }

    private static string Amount(decimal amount) => PaymentHistory.Amount(amount);

    /// <summary>Hand-over fields of the loan's resource in display order; none without a resource.</summary>
    public async Task<List<BookingField>> GetHandOverFieldsAsync(Booking booking, CancellationToken ct = default) =>
        booking.ResourceId is { } resourceId && await resources.GetAsync(resourceId, ct) is { } resource
            ? BookingFieldRules.For(resource, BookingFieldPhase.HandOver)
            : [];

    /// <summary>
    /// Hands over a reserved loan ("Complete bookings") with the answers to its hand-over fields (key → raw value) and, if given, changed
    /// devices. Allowed from the local day of the start until the end.
    /// </summary>
    public async Task<BookingResult> HandOverAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?>? values,
        IReadOnlyList<string>? devices = null, CancellationToken ct = default)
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

            if (!who.MayComplete)
            {
                return BookingResult.Fail(BookingProblemCode.NotAllowed);
            }

            if (LoanRules.HandOverProblem(loaded, clock.Now) is { } problem)
            {
                return BookingResult.Fail(problem);
            }

            booking = loaded;
            var fields = await GetHandOverFieldsAsync(booking, ct);
            var problems = BookingFieldRules.Check(fields, values, BookingFieldGiver.Staff);
            var cleaned = devices is null ? null : LoanRules.CleanDevices(devices);
            if (cleaned is not null)
            {
                problems.AddRange(LoanRules.CheckDevices(cleaned, required: booking.ResourceId is null));
            }

            if (problems.Count > 0)
            {
                return new BookingResult(problems);
            }

            var changes = new List<BookingFieldChange>();
            var answers = BookingFieldRules.Resolve(fields, values, BookingFieldGiver.Staff, actorId);
            booking.FieldValues.AddRange(answers);
            var lines = BookingHistory.FeedbackLines(booking, answers, localizer);
            if (lines.Count > 0)
            {
                changes.Add(new BookingFieldChange(BookingFields.HandOver, [], lines));
            }

            if (cleaned is not null && !cleaned.SequenceEqual(booking.Devices))
            {
                changes.Add(new BookingFieldChange(BookingFields.Devices, [.. booking.Devices], cleaned));
                SetDevices(booking, cleaned);
            }

            booking.HandedOverAt = clock.UtcNow;
            booking.HandedOverById = actorId;
            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.HandedOver, changes));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Bookings.LoanHandedOver, booking, null, ct);
        return new BookingResult([], booking.Id);
    }

    /// <summary>Changes the devices of a loan that is not returned or cancelled ("Complete bookings").</summary>
    public async Task<BookingResult> SetDevicesAsync(ClaimsPrincipal actor, int id, IReadOnlyList<string> devices, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var booking = await LoadAsync(db, id, ct);
        if (booking is null || !await MaySeeAsync(db, who, booking, ct))
        {
            return BookingResult.Fail(BookingProblemCode.BookingNotFound);
        }

        if (!who.MayComplete)
        {
            return BookingResult.Fail(BookingProblemCode.NotAllowed);
        }

        if (booking switch
            {
                { IsLoan: false } => BookingProblemCode.NotALoan,
                { IsCancelled: true } => BookingProblemCode.Cancelled,
                { IsCompleted: true } => BookingProblemCode.AlreadyCompleted,
                _ => (BookingProblemCode?)null,
            } is { } code)
        {
            return BookingResult.Fail(code);
        }

        var cleaned = LoanRules.CleanDevices(devices);
        if (LoanRules.CheckDevices(cleaned, required: booking.ResourceId is null) is { Count: > 0 } problems)
        {
            return new BookingResult(problems);
        }

        if (cleaned.SequenceEqual(booking.Devices))
        {
            return new BookingResult([], id);
        }

        db.BookingChanges.Add(Entry(id, actorId, BookingChangeKind.Changed, [new BookingFieldChange(BookingFields.Devices, [.. booking.Devices], cleaned)]));
        SetDevices(booking, cleaned);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new BookingResult([], id);
    }

    /// <summary>
    /// The amount an extension of loan <paramref name="id"/> to <paramref name="newEnd"/> adds at its stored prices; for a loan without a
    /// resource <paramref name="addedAmount"/>. Null if the loan does not exist.
    /// </summary>
    public async Task<decimal?> GetExtensionAmountAsync(int id, DateTime newEnd, decimal? addedAmount = null, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct);
        return booking is null ? null : Added(booking, newEnd, addedAmount);
    }

    private static decimal Added(Booking booking, DateTime newEnd, decimal? addedAmount) =>
        booking.ResourceId is null
            ? addedAmount ?? 0m
            : newEnd <= booking.End ? 0m : BookingPrice.For(booking.Rates, booking.Start, newEnd) - BookingPrice.For(booking.Rates, booking.Start, booking.End);

    /// <summary>
    /// Extends a loan to <paramref name="newEnd"/> before its end: by its user or holders of "Book for others", a loan without a resource
    /// only by them with <paramref name="addedAmount"/>. Checked like a change of the end; the added amount is paid in the same transaction
    /// with <paramref name="payment"/>, otherwise nothing is saved.
    /// </summary>
    public async Task<BookingResult> ExtendAsync(ClaimsPrincipal actor, int id, DateTime newEnd, ExtensionPayment payment,
        decimal? addedAmount = null, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        var details = string.IsNullOrWhiteSpace(payment.Details) ? null : payment.Details.Trim();
        if (details?.Length > Payment.DetailsMaxLength)
        {
            return BookingResult.Fail(new BookingProblem(BookingProblemCode.PaymentDetailsTooLong, Field: BookingFields.Payment));
        }

        if (!LoanRules.IsValidAmount(addedAmount))
        {
            return BookingResult.Fail(new BookingProblem(BookingProblemCode.PriceInvalid, Field: BookingFields.Price));
        }

        Booking booking;
        PaymentSync? sync = null;
        WalletMove? move = null;
        List<BookingProblem> warnings = [];
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded is null || !await MaySeeAsync(db, who, loaded, ct))
            {
                return BookingResult.Fail(BookingProblemCode.BookingNotFound);
            }

            if (loaded.UserId is null || (loaded.ResourceId is null || loaded.UserId != actorId) && !who.IsStaff)
            {
                return BookingResult.Fail(loaded.IsLoan ? BookingProblemCode.NotAllowed : BookingProblemCode.NotALoan);
            }

            if (LoanRules.ExtendProblem(loaded, newEnd, clock.Now) is { } problem)
            {
                return BookingResult.Fail(problem);
            }

            booking = loaded;
            if (booking.ResourceId is { } resourceId)
            {
                var checks = await ExtensionProblemsAsync(db, actorId, booking, resourceId, newEnd, ct);
                if (checks.Problems.Count > 0)
                {
                    return new BookingResult(checks.Problems);
                }

                warnings = checks.Warnings;
            }

            var added = Added(booking, newEnd, addedAmount);
            var subject = PaymentSubject.Booking(id);
            var before = await PaymentLedger.StateAsync(db, subject, booking.Total, ct);
            var oldTotal = booking.Total;
            var oldEnd = booking.End;
            if (added > 0 && booking.BudgetId is null && payment.Kind == ExtensionPaymentKind.Budget
                || added > 0 && booking.BudgetId is not null && payment.Kind != ExtensionPaymentKind.Budget
                || payment.Kind == ExtensionPaymentKind.Manual && added > 0 && !who.IsStaff)
            {
                return BookingResult.Fail(new BookingProblem(BookingProblemCode.ExtensionNotPaid, Field: BookingFields.Payment, Amount: added));
            }

            if (added > 0 && booking.BudgetId is not null)
            {
                var request = new BookingRequest(booking.UserId, booking.Start, newEnd, 0, [], BudgetId: booking.BudgetId,
                    BudgetPurpose: booking.BudgetPurpose);
                if (await BudgetProblemsAsync(db, request, oldTotal + added, booking, ct) is { Count: > 0 } budget)
                {
                    return new BookingResult(budget);
                }
            }

            if (added > 0 && booking.BudgetId is null && (payment.Kind == ExtensionPaymentKind.Wallet || payment.UseWallet))
            {
                var balance = await WalletLedger.BalanceAsync(db, booking.UserId, ct);
                if (payment.Kind == ExtensionPaymentKind.Wallet && balance < added || balance <= 0)
                {
                    return BookingResult.Fail(new BookingProblem(BookingProblemCode.WalletBalanceTooLow, Field: BookingFields.Payment, Amount: balance));
                }
            }

            booking.End = newEnd;
            if (booking.ResourceId is null)
            {
                booking.ManualPrice = (booking.ManualPrice ?? 0m) + added;
            }

            booking.ChangedAt = clock.UtcNow;
            booking.ChangedById = actorId;
            var changes = new List<BookingFieldChange> { new(BookingFields.Interval, FieldHistory.Interval(booking.Start, oldEnd), FieldHistory.Interval(booking.Start, newEnd)) };
            if (booking.ResourceId is null && added > 0)
            {
                changes.Add(new BookingFieldChange(BookingFields.Price, [Amount(oldTotal - booking.LateFee)], [Amount(booking.ManualPrice!.Value)]));
            }

            await db.SaveChangesAsync(ct);
            if (added > 0 && booking.BudgetId is null)
            {
                var paid = 0m;
                if (payment.Kind == ExtensionPaymentKind.Wallet || payment.UseWallet)
                {
                    paid = await WalletLedger.PayAsync(db, booking.UserId, subject, added, actorId, clock.UtcNow, ct);
                    move = paid > 0 ? new WalletMove(booking.UserId, WalletTransactionKind.Payment, paid) : null;
                }

                var manual = payment.Kind == ExtensionPaymentKind.Manual ? before.Manual + added - paid : before.Manual;
                sync = await PaymentLedger.SyncAsync(db, subject, booking.Total, actorId, clock.UtcNow, ct, manual: manual,
                    details: payment.Kind == ExtensionPaymentKind.Manual ? details : null, setDetails: payment.Kind == ExtensionPaymentKind.Manual && details is not null,
                    before: before);
                changes.AddRange(sync.Changes);
            }

            db.BookingChanges.Add(Entry(id, actorId, BookingChangeKind.Extended, changes));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Bookings.LoanExtended, booking, null, ct);
        if (move is not null)
        {
            await RecordWalletAsync(actor, [move], ct);
        }

        if (sync is { StatusChanged: true })
        {
            await RecordPaymentAsync(actor, booking, sync.After.Status, ct);
        }

        await NotifyAsync(EmailTypes.BookingChanged, booking, actorId, ct);
        return new BookingResult([], id, warnings);
    }

    /// <summary>
    /// Rules of the resource for the whole interval up to <paramref name="newEnd"/> (only those about the interval, access and bookability)
    /// and conflicts of the added time.
    /// </summary>
    private async Task<(List<BookingProblem> Problems, List<BookingProblem> Warnings)> ExtensionProblemsAsync(ApplicationDbContext db, string actorId,
        Booking booking, int resourceId, DateTime newEnd, CancellationToken ct)
    {
        var problems = new List<BookingProblem>();
        var warnings = new List<BookingProblem>();
        var resource = await resources.GetAsync(resourceId, ct);
        if (resource is null)
        {
            return ([new BookingProblem(BookingProblemCode.ResourceNotFound, Field: BookingFields.Resource)], warnings);
        }

        var valueIds = booking.Values.Select(v => v.ValueId).OfType<int>().ToList();
        var issues = await resources.CheckBookingAsync(actorId, booking.UserId!, resourceId, booking.Start, newEnd, valueIds, ct);
        foreach (var issue in issues ?? [])
        {
            if (issue.Violation is BookingViolation.InvalidInterval or BookingViolation.NotOnSlotBoundary or BookingViolation.DurationNotMultipleOfStep
                or BookingViolation.OutsideOpeningHours or BookingViolation.NoAccess or BookingViolation.NotBookable)
            {
                (issue.Warning ? warnings : problems).Add(new(BookingProblemCode.ResourceRule, resource.LocalName(), issue, BookingFields.Interval));
            }
        }

        var ignoresBuffers = (resource.BufferBeforeMinutes > 0 || resource.BufferAfterMinutes > 0) && (await resources.GetPartyAsync(actorId, ct)).IgnoresBuffers;
        var plan = new Plan(resource, BookingRules.SelectedValues(resource, valueIds), problems, warnings, ignoresBuffers, []);
        problems.AddRange(await ConflictsAsync(db, plan, booking.End, newEnd, booking.Id, unblocked: false, ct));
        return (problems, warnings);
    }

    /// <summary>
    /// Creates a loan without a resource ("Book for others") for <see cref="LoanRequest.UserId"/> with at least one device and an optional
    /// price; not checked against conflicts or rules.
    /// </summary>
    public async Task<BookingResult> CreateLoanAsync(ClaimsPrincipal actor, LoanRequest request, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        if (!who.IsStaff)
        {
            return BookingResult.Fail(BookingProblemCode.NotAllowed);
        }

        var devices = LoanRules.CleanDevices(request.Devices);
        var problems = LoanRules.CheckDevices(devices, required: true);
        if (request.End <= request.Start)
        {
            problems.Add(new(BookingProblemCode.ResourceRule, Issue: new BookingIssue(BookingViolation.InvalidInterval), Field: BookingFields.Interval));
        }

        if (!LoanRules.IsValidAmount(request.Price))
        {
            problems.Add(new(BookingProblemCode.PriceInvalid, Field: BookingFields.Price));
        }

        if (request.Note is { Length: > Booking.NoteMaxLength })
        {
            problems.Add(new(BookingProblemCode.NoteTooLong, Field: BookingFields.Note, Count: Booking.NoteMaxLength));
        }

        if (request.UserId != actorId && await IsDeactivatedAsync(request.UserId, ct))
        {
            problems.Add(new(BookingProblemCode.UserDeactivated));
        }

        await using (var check = await dbFactory.CreateDbContextAsync(ct))
        {
            if (!await check.Users.AnyAsync(u => u.Id == request.UserId, ct))
            {
                problems.Add(new(BookingProblemCode.UserNotFound));
            }
        }

        if (problems.Count > 0)
        {
            return new BookingResult(problems);
        }

        var culture = CultureInfo.CurrentUICulture.Name;
        var booking = new Booking
        {
            ResourceId = null,
            ResourceName = LoanRules.NameOf(devices),
            UserId = request.UserId,
            BookedById = actorId,
            Start = request.Start,
            End = request.End,
            Note = BookingAttributeRules.Clean(request.Note),
            CreatedAt = clock.UtcNow,
            ScheduledAt = clock.Now,
            SendReminder = true,
            Culture = LocalizationExtensions.SupportedCultures.Contains(culture) ? culture : LocalizationExtensions.DefaultCulture,
            IsLoan = true,
            Devices = devices,
            ManualPrice = request.Price is > 0 ? request.Price : null,
        };
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Bookings.Add(booking);
            await db.SaveChangesAsync(ct);
            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Created));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Bookings.Created, booking, null, ct);
        await NotifyAsync(EmailTypes.BookingConfirmation, booking, actorId, ct);
        return new BookingResult([], booking.Id);
    }

    /// <summary>
    /// Loans for the loans page ("Complete bookings"): reserved loans starting today or earlier that have not ended, lent and overdue loans;
    /// overdue first, then by end. Null without permission.
    /// </summary>
    public async Task<List<LoanSummary>?> GetLoansAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        var who = await ActorAsync(UserId(actor), ct);
        if (!who.MayComplete)
        {
            return null;
        }

        var now = clock.Now;
        var endOfToday = now.Date.AddDays(1);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var loans = await db.Bookings.AsNoTracking()
            .Where(b => b.IsLoan && b.CancelledAt == null && b.CompletedAt == null
                        && (b.HandedOverAt != null || (b.Start < endOfToday && b.End > now)))
            .ToListAsync(ct);
        var people = await PeopleAsync(db, loans.Select(b => b.UserId), ct);
        return loans
            .Select(b => new LoanSummary(b.Id, b.UserId is null ? null : people.GetValueOrDefault(b.UserId), BookingFormat.Resource(b), b.Devices,
                b.Start, b.End, b.LoanStateAt(now)!.Value))
            .OrderBy(l => l.State == LoanState.Overdue ? 0 : 1)
            .ThenBy(l => l.End)
            .ToList();
    }

    /// <summary>Late fee of <paramref name="booking"/> returned at <paramref name="returned"/> from the current settings of its resource.</summary>
    private async Task<decimal> LateFeeAsync(Booking booking, DateTime returned, CancellationToken ct) =>
        booking.ResourceId is { } resourceId && await resources.GetAsync(resourceId, ct) is { } resource
            ? LoanRules.LateFee(resource.LateFeeKind, resource.LateFee, resource.LateFeeUnit, booking.Rates, resource.SlotMinutes, booking.End, returned)
            : 0m;

    /// <summary>Late fee a return now would add, for the return dialog.</summary>
    public async Task<decimal> GetLateFeeAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct);
        return booking is { IsLoan: true, IsCompleted: false } ? await LateFeeAsync(booking, clock.Now, ct) : 0m;
    }
}
