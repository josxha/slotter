using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public class BookingPolicyTests
{
    // Booking of "jdoe" for Wednesday 13:00–14:00.
    private static readonly DateTime Start = new(2027, 1, 6, 13, 0, 0);
    private static readonly DateTime End = Start.AddHours(1);
    private static readonly BookingActor Jdoe = new("jdoe", IsAdministrator: false, MayBookForOthers: false, MayViewAll: false);
    private static readonly BookingActor Assistant = new("assistant", IsAdministrator: false, MayBookForOthers: true, MayViewAll: true);
    private static readonly BookingActor Admin = new("admin", IsAdministrator: true, MayBookForOthers: true, MayViewAll: true);

    private static BookingProblem? Cancel(BookingActor actor, DateTime now, params int?[] deadlines) =>
        BookingPolicy.CancelProblem(actor, "jdoe", Start, End, cancelled: false, deadlines, now);

    [Fact]
    public void Within_the_deadline()
    {
        Assert.Null(Cancel(Jdoe, new DateTime(2027, 1, 4, 12, 0, 0), 1440));
        Assert.Null(Cancel(Jdoe, new DateTime(2027, 1, 5, 13, 0, 0), 1440));
    }

    [Fact]
    public void Deadline_passed()
    {
        var problem = Cancel(Jdoe, new DateTime(2027, 1, 5, 14, 0, 0), 1440);
        Assert.Equal(new BookingProblem(BookingProblemCode.CancellationDeadlinePassed, From: new DateTime(2027, 1, 5, 13, 0, 0)), problem);
    }

    [Fact]
    public void Self_cancellation_disabled()
    {
        Assert.Equal(BookingProblemCode.SelfCancellationDisabled, Cancel(Jdoe, new DateTime(2027, 1, 4, 12, 0, 0), (int?)null)?.Code);
        Assert.Equal(BookingProblemCode.SelfCancellationDisabled, Cancel(Jdoe, new DateTime(2027, 1, 4, 12, 0, 0), 60, null)?.Code);
    }

    [Fact]
    public void Several_resources_use_the_longest_deadline()
    {
        Assert.Equal(BookingProblemCode.CancellationDeadlinePassed, Cancel(Jdoe, Start.AddMinutes(-120), 60, 1440)?.Code);
        Assert.Null(Cancel(Jdoe, Start.AddMinutes(-120), 60, 90));
    }

    [Fact]
    public void Staff_cancels_after_the_deadline_until_the_end()
    {
        Assert.Null(Cancel(Assistant, Start.AddMinutes(-30), (int?)null));
        Assert.Null(Cancel(Assistant, Start.AddMinutes(30), 1440));
        Assert.Equal(BookingProblemCode.Ended, Cancel(Assistant, End, 1440)?.Code);
    }

    [Fact]
    public void Staff_cancels_own_booking_like_a_user_but_administrators_always()
    {
        var own = BookingPolicy.CancelProblem(Assistant, "assistant", Start, End, false, [1440], Start.AddMinutes(-30));
        Assert.Equal(BookingProblemCode.CancellationDeadlinePassed, own?.Code);
        Assert.Null(BookingPolicy.CancelProblem(Admin, "admin", Start, End, false, [null], Start.AddMinutes(-30)));
    }

    [Fact]
    public void Other_user_cannot_cancel_and_cancelled_booking_stays_cancelled()
    {
        Assert.Equal(BookingProblemCode.NotAllowed, Cancel(new BookingActor("anna", false, false, false), Start.AddDays(-3), 1440)?.Code);
        Assert.Equal(BookingProblemCode.Cancelled,
            BookingPolicy.CancelProblem(Admin, "jdoe", Start, End, cancelled: true, [1440], Start.AddDays(-3))?.Code);
    }

    [Fact]
    public void Own_booking_cannot_be_changed_without_book_for_others()
    {
        Assert.Equal(BookingProblemCode.OwnBookingCannotBeChanged, BookingPolicy.ChangeProblem(Jdoe, "jdoe", End, false, Start.AddDays(-1))?.Code);
    }

    [Fact]
    public void Staff_changes_own_bookings_until_the_end()
    {
        Assert.Null(BookingPolicy.ChangeProblem(Admin, "admin", End, false, Start.AddDays(-1)));
        Assert.Null(BookingPolicy.ChangeProblem(Assistant, Assistant.UserId, End, false, Start.AddMinutes(30)));
        Assert.Equal(BookingProblemCode.Ended, BookingPolicy.ChangeProblem(Assistant, Assistant.UserId, End, false, End)?.Code);
        var withoutViewing = Assistant with { MayViewAll = false };
        Assert.Null(BookingPolicy.ChangeProblem(withoutViewing, withoutViewing.UserId, End, false, Start));
    }

    [Fact]
    public void Staff_changes_bookings_of_others_until_the_end()
    {
        Assert.Null(BookingPolicy.ChangeProblem(Assistant, "jdoe", End, false, Start.AddMinutes(30)));
        Assert.Null(BookingPolicy.ChangeProblem(Admin, null, End, false, Start));
        Assert.Equal(BookingProblemCode.Ended, BookingPolicy.ChangeProblem(Assistant, "jdoe", End, false, End)?.Code);
        Assert.Equal(BookingProblemCode.NotAllowed, BookingPolicy.ChangeProblem(new BookingActor("anna", false, false, false), "jdoe", End, false, Start)?.Code);
    }
}
