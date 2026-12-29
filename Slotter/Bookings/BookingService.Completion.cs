using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Payments;

namespace Slotter.Bookings;

/// <summary>
/// Feedback and completion of a booking for the current user. <see cref="StaffFields"/> and <see cref="UserFields"/> are the current feedback
/// fields of the booking's resources that each side answers; <see cref="Givers"/> names the users who gave stored answers.
/// </summary>
public sealed record BookingCompletion(
    BookingPerson? CompletedBy,
    bool CanComplete,
    bool CanGiveFeedback,
    IReadOnlyList<BookingField> StaffFields,
    IReadOnlyList<BookingField> UserFields,
    IReadOnlyDictionary<string, BookingPerson> Givers)
{
    public static readonly BookingCompletion None = new(null, false, false, [], [], new Dictionary<string, BookingPerson>());

    /// <summary>Rows of the stored answers of <paramref name="phase"/>; a deleted user is shown as <paramref name="deletedUser"/>.</summary>
    public List<BookingFieldRow> Rows(Booking booking, BookingFieldPhase phase, IStringLocalizer localizer, string deletedUser) =>
        Rows(booking.FieldValues.Where(v => v.Phase == phase), localizer, deletedUser);

    /// <summary>
    /// Rows of the feedback given so far, for staff completing the booking: answers to fields for either side are left out, staff see them
    /// as the current answer to keep or change.
    /// </summary>
    public List<BookingFieldRow> FeedbackBeforeCompletion(Booking booking, IStringLocalizer localizer, string deletedUser)
    {
        var shared = StaffFields.Where(f => f.FilledBy == BookingFieldFilledBy.Either).Select(f => f.Id).ToHashSet();
        return Rows(booking.FieldValues.Where(v => v.Phase == BookingFieldPhase.Feedback && !(v.FieldId is { } id && shared.Contains(id))),
            localizer, deletedUser);
    }

    /// <summary>Raw input values (key → value) of the stored answers of <paramref name="giver"/> to the feedback fields they answer.</summary>
    public Dictionary<string, string?> Inputs(Booking booking, BookingFieldGiver giver) =>
        BookingFieldRules.Inputs(booking.FieldValues, giver == BookingFieldGiver.User ? UserFields : StaffFields, BookingFieldPhase.Feedback, giver);

    private List<BookingFieldRow> Rows(IEnumerable<BookingFieldValue> values, IStringLocalizer localizer, string deletedUser) =>
        BookingFieldRules.Rows(values, id => id is not null && Givers.TryGetValue(id, out var person) ? person.Display : deletedUser, localizer);
}

public sealed partial class BookingService
{
    /// <summary>
    /// Completes a booking that has ended with the answers of <paramref name="actor"/> (holder of "complete bookings") to the feedback
    /// fields for staff, both or either (key → raw value, see <see cref="BookingFieldRules.Key"/>). <paramref name="shown"/> are the values
    /// staff started with: an answer to a field for either side replaces the shared answer only where it differs from them, so an answer the
    /// user changed meanwhile stays. Records the completion with the answers staff gave or changed in the history and the event log.
    /// </summary>
    public async Task<BookingResult> CompleteAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?>? values,
        IReadOnlyDictionary<string, string?>? shown = null, bool waiveLateFee = false, CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        Booking booking;
        PaymentSync? sync = null;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await LoadAsync(db, id, ct);
            if (loaded is null || !await MaySeeAsync(db, who, loaded, ct))
            {
                return BookingResult.Fail(BookingProblemCode.BookingNotFound);
            }

            if (BookingPolicy.CompleteProblem(who, loaded.IsCancelled, loaded.IsCompleted, loaded.End, clock.Now, LoanHandedOver(loaded)) is { } problem)
            {
                return BookingResult.Fail(problem);
            }

            booking = loaded;
            var feedback = await FeedbackFieldsAsync(booking, ct);
            var fields = BookingFieldRules.AnsweredBy(feedback, BookingFieldGiver.Staff);
            if (BookingFieldRules.Check(fields, values, BookingFieldGiver.Staff) is { Count: > 0 } problems)
            {
                return new BookingResult(problems);
            }

            var answers = BookingFieldRules.Resolve(feedback, values, BookingFieldGiver.Staff, actorId);
            var given = BookingFieldRules.Apply(booking.FieldValues, fields, answers, BookingFieldPhase.Feedback, BookingFieldGiver.Staff,
                shown is null ? null : BookingFieldRules.Resolve(feedback, shown, BookingFieldGiver.Staff, actorId));
            var paymentBefore = await PaymentLedger.StateAsync(db, PaymentSubject.Booking(id), booking.Total, ct);
            booking.CompletedAt = clock.UtcNow;
            booking.CompletedById = actorId;
            var changes = new List<BookingFieldChange>();
            var lines = BookingHistory.FeedbackLines(booking, given, localizer);
            if (lines.Count > 0)
            {
                changes.Add(new BookingFieldChange(BookingFields.Feedback, [], lines));
            }

            if (booking.IsLoan)
            {
                var now = clock.Now;
                // Returned before the start (hand-over is allowed on the start day): the loan occupied nothing.
                booking.ReturnedAt = now < booking.Start ? booking.Start : now;
                booking.LateFee = waiveLateFee ? 0m : await LateFeeAsync(booking, now, ct);
                if (booking.LateFee > 0)
                {
                    changes.Add(new BookingFieldChange(BookingFields.LateFee, [], [Amount(booking.LateFee)]));
                }
            }

            db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Completed, changes));
            await db.SaveChangesAsync(ct);
            if (booking.LateFee > 0 && booking.BudgetId is null)
            {
                sync = await PaymentLedger.SyncAsync(db, PaymentSubject.Booking(id), booking.Total, actorId, clock.UtcNow, ct, before: paymentBefore);
                AddPaymentHistory(db, id, actorId, sync);
                await db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        if (sync is { StatusChanged: true })
        {
            await RecordPaymentAsync(actor, booking, sync.After.Status, ct);
        }

        await RecordAsync(actor, EventTypes.Bookings.Completed, booking, null, ct);
        return new BookingResult([], booking.Id);
    }

    /// <summary>
    /// Saves the answers of the user the booking is for to the feedback fields for the user, both or either, from the end of the booking until
    /// it is completed. Replaces earlier answers of the user and changed shared answers; a change is recorded in the history. Required fields
    /// for either side may stay empty here.
    /// </summary>
    public async Task<BookingResult> GiveFeedbackAsync(ClaimsPrincipal actor, int id, IReadOnlyDictionary<string, string?>? values,
        CancellationToken ct = default)
    {
        var actorId = UserId(actor);
        var who = await ActorAsync(actorId, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var booking = await LoadAsync(db, id, ct);
        var userOf = booking is null ? null : await UserOfAsync(db, booking, ct);
        if (booking is null || !MaySee(who, userOf))
        {
            return BookingResult.Fail(BookingProblemCode.BookingNotFound);
        }

        if (BookingPolicy.FeedbackProblem(who, userOf, booking.IsCancelled, booking.IsCompleted, booking.End, clock.Now, LoanHandedOver(booking)) is { } problem)
        {
            return BookingResult.Fail(problem);
        }

        var feedback = await FeedbackFieldsAsync(booking, ct);
        var fields = BookingFieldRules.AnsweredBy(feedback, BookingFieldGiver.User);
        if (BookingFieldRules.Check(fields, values, BookingFieldGiver.User) is { Count: > 0 } problems)
        {
            return new BookingResult(problems);
        }

        var mine = () => BookingFieldRules.Own(booking.FieldValues, fields, BookingFieldPhase.Feedback, BookingFieldGiver.User);
        var before = BookingHistory.FeedbackLines(booking, mine(), localizer);
        BookingFieldRules.Apply(booking.FieldValues, fields, BookingFieldRules.Resolve(feedback, values, BookingFieldGiver.User, actorId),
            BookingFieldPhase.Feedback, BookingFieldGiver.User);
        var after = BookingHistory.FeedbackLines(booking, mine(), localizer);
        if (before.SequenceEqual(after))
        {
            return new BookingResult([], booking.Id);
        }

        db.BookingChanges.Add(Entry(booking.Id, actorId, BookingChangeKind.Feedback, [new BookingFieldChange(BookingFields.Feedback, before, after)]));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new BookingResult([], booking.Id);
    }

    /// <summary>Current feedback fields of the resource of <paramref name="booking"/>, in display order.</summary>
    private async Task<List<BookingField>> FeedbackFieldsAsync(Booking booking, CancellationToken ct) =>
        booking.ResourceId is { } resourceId && await resources.GetAsync(resourceId, ct) is { } resource
            ? BookingFieldRules.For(resource, BookingFieldPhase.Feedback)
            : [];

    /// <summary>What <paramref name="who"/> can do after the end of <paramref name="booking"/> for <paramref name="userOf"/>.</summary>
    private async Task<BookingCompletion> CompletionAsync(ApplicationDbContext db, BookingActor who, Booking booking, string? userOf,
        CancellationToken ct)
    {
        var feedback = await FeedbackFieldsAsync(booking, ct);
        var now = clock.Now;
        var userFields = BookingFieldRules.AnsweredBy(feedback, BookingFieldGiver.User);
        var people = await PeopleAsync(db, [booking.CompletedById, .. booking.FieldValues.Select(v => v.GivenById)], ct);
        return new BookingCompletion(
            people.GetValueOrDefault(booking.CompletedById ?? ""),
            BookingPolicy.CompleteProblem(who, booking.IsCancelled, booking.IsCompleted, booking.End, now, LoanHandedOver(booking)) is null,
            userFields.Count > 0
            && BookingPolicy.FeedbackProblem(who, userOf, booking.IsCancelled, booking.IsCompleted, booking.End, now, LoanHandedOver(booking)) is null,
            BookingFieldRules.AnsweredBy(feedback, BookingFieldGiver.Staff),
            userFields,
            people);
    }
}
