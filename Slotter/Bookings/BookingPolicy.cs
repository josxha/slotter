namespace Slotter.Bookings;

/// <summary>The acting user with the permissions that matter for cancelling and changing.</summary>
/// <param name="MayBookForOthers">Holds "book for others".</param>
/// <param name="MayViewAll">Holds "view bookings" or is an administrator: sees every booking.</param>
/// <param name="MayComplete">Holds "complete bookings" or is an administrator: sees and completes every booking.</param>
public sealed record BookingActor(string UserId, bool IsAdministrator, bool MayBookForOthers, bool MayViewAll, bool MayComplete = false)
{
    /// <summary>Staff may cancel and change bookings of other users.</summary>
    public bool IsStaff => IsAdministrator || MayBookForOthers;
}

/// <summary>Who may cancel or change a booking, and until when. Pure; times are local.</summary>
public static class BookingPolicy
{
    /// <summary>
    /// Last moment the user a booking is for may cancel it: start minus the longest deadline of its resources.
    /// Null if a resource has no deadline (self-cancellation disabled) or the booking has no resources.
    /// </summary>
    public static DateTime? SelfCancelUntil(DateTime start, IReadOnlyCollection<int?> deadlineMinutes)
    {
        if (deadlineMinutes.Count == 0 || deadlineMinutes.Any(d => d is null))
        {
            return null;
        }

        return start.AddMinutes(-deadlineMinutes.Max(d => d!.Value));
    }

    /// <summary>Null if <paramref name="actor"/> may cancel the booking at <paramref name="now"/>, otherwise the reason.</summary>
    public static BookingProblem? CancelProblem(
        BookingActor actor, string? bookingUserId, DateTime start, DateTime end, bool cancelled, IReadOnlyCollection<int?> deadlineMinutes,
        DateTime now)
    {
        if (cancelled)
        {
            return new(BookingProblemCode.Cancelled);
        }

        if (now >= end)
        {
            return new(BookingProblemCode.Ended);
        }

        var own = bookingUserId == actor.UserId;
        if (actor.IsAdministrator || (actor.MayBookForOthers && !own))
        {
            return null;
        }

        if (!own)
        {
            return new(BookingProblemCode.NotAllowed);
        }

        return SelfCancelUntil(start, deadlineMinutes) switch
        {
            null => new(BookingProblemCode.SelfCancellationDisabled),
            var until when now > until => new(BookingProblemCode.CancellationDeadlinePassed, From: until),
            _ => null,
        };
    }

    /// <summary>Null if <paramref name="actor"/> may change the booking at <paramref name="now"/>, otherwise the reason.</summary>
    public static BookingProblem? ChangeProblem(BookingActor actor, string? bookingUserId, DateTime end, bool cancelled, DateTime now)
    {
        if (cancelled)
        {
            return new(BookingProblemCode.Cancelled);
        }

        if (now >= end)
        {
            return new(BookingProblemCode.Ended);
        }

        if (actor.IsStaff)
        {
            return null;
        }

        return bookingUserId == actor.UserId ? new(BookingProblemCode.OwnBookingCannotBeChanged) : new(BookingProblemCode.NotAllowed);
    }

    /// <summary>Null if <paramref name="actor"/> may complete the booking at <paramref name="now"/>, otherwise the reason.</summary>
    public static BookingProblem? CompleteProblem(BookingActor actor, bool cancelled, bool completed, DateTime end, DateTime now) =>
        !actor.MayComplete ? new(BookingProblemCode.NotAllowed) : AfterEndProblem(cancelled, completed, end, now);

    /// <summary>
    /// Null if <paramref name="actor"/>, the user the booking is for, may give feedback at <paramref name="now"/>: from the end until the
    /// booking is completed. Otherwise the reason.
    /// </summary>
    public static BookingProblem? FeedbackProblem(BookingActor actor, string? bookingUserId, bool cancelled, bool completed, DateTime end,
        DateTime now) =>
        bookingUserId != actor.UserId ? new(BookingProblemCode.NotAllowed) : AfterEndProblem(cancelled, completed, end, now);

    private static BookingProblem? AfterEndProblem(bool cancelled, bool completed, DateTime end, DateTime now)
    {
        if (cancelled)
        {
            return new(BookingProblemCode.Cancelled);
        }

        if (completed)
        {
            return new(BookingProblemCode.AlreadyCompleted);
        }

        return now < end ? new(BookingProblemCode.NotEnded) : null;
    }
}
