namespace Slotter.Events;

/// <summary>Reason a registration operation is rejected. UI text from resx <c>Registration_Problem_{name}</c>.</summary>
public enum RegistrationProblemCode
{
    NotAllowed,
    NotFound,

    /// <summary>The event is cancelled or has registration off.</summary>
    NotOpen,

    /// <summary>The event has started.</summary>
    Closed,
    NoAccess,
    AlreadyRegistered,
    NoPlacesLeft,
    NotRegistered,

    /// <summary>The event has ended; participants are no longer removed.</summary>
    Ended,
    NotStarted,
    NoFee,
    ReasonTooLong,

    /// <summary>An answer is missing or invalid; <see cref="RegistrationProblem.Field"/> names the question.</summary>
    Answer,

    /// <summary>The event has a free place; the user registers instead of joining the waiting list.</summary>
    PlacesLeft,
    AlreadyWaiting,
    NotWaiting,

    /// <summary>The chosen budget cannot take the fee; <see cref="RegistrationProblem.Detail"/> says why.</summary>
    Budget,

    /// <summary>The payment status of a charged registration follows its budget.</summary>
    ChargedToBudget,

    /// <summary>The wallet is empty; <see cref="RegistrationProblem.Detail"/> carries the balance.</summary>
    Wallet,

    /// <summary>Paying from the wallet: nothing open.</summary>
    AlreadyPaid,

    /// <summary>Refunding manual payments: only cancelled registrations and ended waiting-list entries.</summary>
    NotCancelled,

    /// <summary>Refunding manual payments: none left.</summary>
    NothingToRefund,

    /// <summary>The event requires a quiz and the user holds no valid pass of it.</summary>
    QuizNotPassed,

    /// <summary>Payment details longer than <see cref="Payments.Payment.DetailsMaxLength"/>.</summary>
    PaymentDetailsTooLong,
}

/// <summary>State of an event as the registration rules see it. Times are local wall-clock times.</summary>
/// <param name="ActiveRegistrations">Registrations with status registered.</param>
public sealed record RegistrationEventState(
    EventStatus Status,
    DateTime Start,
    DateTime End,
    bool RegistrationEnabled,
    EventRegistrationAccess Access,
    IReadOnlySet<string> AccessRoleIds,
    int? Places,
    int ActiveRegistrations);

/// <summary>The acting user as the registration rules see them.</summary>
/// <param name="Registration">Status of the user's registration for the event; null if none.</param>
/// <param name="IsResponsible">The user is the event's responsible user.</param>
public sealed record RegistrationUserState(
    IReadOnlySet<string> RoleIds,
    bool IsAdministrator,
    bool CanManageEvents,
    EventRegistrationStatus? Registration,
    bool IsResponsible = false);

/// <summary>Who may view, register, cancel and complete; free of EF Core and UI so it can be unit-tested.</summary>
public static class EventRegistrationRules
{
    /// <summary>Holds a selected role, or access is all signed-in users; administrators always.</summary>
    public static bool HasAccess(RegistrationEventState ev, RegistrationUserState user) =>
        user.IsAdministrator || ev.Access == EventRegistrationAccess.AllUsers || ev.AccessRoleIds.Overlaps(user.RoleIds);

    /// <summary>
    /// Managers; the responsible user; users with a registration of any status; users who may register apart from places and start (scheduled, registration
    /// on, access).
    /// </summary>
    public static bool CanView(RegistrationEventState ev, RegistrationUserState user) =>
        user.CanManageEvents
        || user.IsResponsible
        || user.Registration is not null
        || (ev.Status == EventStatus.Scheduled && ev.RegistrationEnabled && HasAccess(ev, user));

    /// <summary>Null if the user may register now; otherwise the first reason in the order the user can act on it.</summary>
    public static RegistrationProblemCode? RegisterProblem(RegistrationEventState ev, RegistrationUserState user, DateTime now)
    {
        if (ev.Status != EventStatus.Scheduled || !ev.RegistrationEnabled)
        {
            return RegistrationProblemCode.NotOpen;
        }

        if (ev.Start <= now)
        {
            return RegistrationProblemCode.Closed;
        }

        if (user.Registration == EventRegistrationStatus.Registered)
        {
            return RegistrationProblemCode.AlreadyRegistered;
        }

        if (!HasAccess(ev, user))
        {
            return RegistrationProblemCode.NoAccess;
        }

        return ev.Places is { } places && ev.ActiveRegistrations >= places ? RegistrationProblemCode.NoPlacesLeft : null;
    }

    /// <summary>Null if the user may join the waiting list now: the only reason they may not register is that no place is left.</summary>
    public static RegistrationProblemCode? JoinWaitingListProblem(RegistrationEventState ev, RegistrationUserState user, DateTime now) =>
        RegisterProblem(ev, user, now) switch
        {
            RegistrationProblemCode.NoPlacesLeft when user.Registration == EventRegistrationStatus.Waiting => RegistrationProblemCode.AlreadyWaiting,
            RegistrationProblemCode.NoPlacesLeft => null,
            null when user.Registration == EventRegistrationStatus.Waiting => RegistrationProblemCode.AlreadyWaiting,
            null => RegistrationProblemCode.PlacesLeft,
            var problem => problem,
        };

    /// <summary>Null if a waiting-list entry may be left by its user or removed by a manager now (before the start).</summary>
    public static RegistrationProblemCode? LeaveWaitingListProblem(RegistrationEventState ev, EventRegistrationStatus? registration, DateTime now)
    {
        if (registration != EventRegistrationStatus.Waiting)
        {
            return RegistrationProblemCode.NotWaiting;
        }

        return ev.Start <= now ? RegistrationProblemCode.Closed : null;
    }

    /// <summary>
    /// Free places to announce to the waiting list now: the free places (<see cref="UnlimitedPlaces"/> without places), if the event is
    /// scheduled, has registration on and has not started; otherwise 0.
    /// </summary>
    public static int AnnounceableFreePlaces(RegistrationEventState ev, DateTime now) =>
        ev.Status != EventStatus.Scheduled || !ev.RegistrationEnabled || ev.Start <= now ? 0
        : ev.Places is { } places ? Math.Max(0, places - ev.ActiveRegistrations)
        : UnlimitedPlaces;

    /// <summary>Stands for the free places of an event without a limit.</summary>
    public const int UnlimitedPlaces = int.MaxValue;

    /// <summary>Null if the participant may cancel their own registration now.</summary>
    public static RegistrationProblemCode? CancelOwnProblem(RegistrationEventState ev, EventRegistrationStatus? registration, DateTime now)
    {
        if (registration != EventRegistrationStatus.Registered)
        {
            return RegistrationProblemCode.NotRegistered;
        }

        return ev.Start <= now ? RegistrationProblemCode.Closed : null;
    }

    /// <summary>Null if a manager may remove a registered participant now.</summary>
    public static RegistrationProblemCode? RemoveProblem(RegistrationEventState ev, EventRegistrationStatus registration, DateTime now)
    {
        if (registration != EventRegistrationStatus.Registered)
        {
            return RegistrationProblemCode.NotRegistered;
        }

        return ev.End <= now ? RegistrationProblemCode.Ended : null;
    }

    /// <summary>Null if a manager may set or remove the completion mark now.</summary>
    public static RegistrationProblemCode? CompleteProblem(RegistrationEventState ev, EventRegistrationStatus registration, DateTime now)
    {
        if (registration != EventRegistrationStatus.Registered)
        {
            return RegistrationProblemCode.NotRegistered;
        }

        return ev.Start > now ? RegistrationProblemCode.NotStarted : null;
    }

    /// <summary>Free places; null if the event has no limit. Never negative.</summary>
    public static int? FreePlaces(int? places, int activeRegistrations) =>
        places is { } p ? Math.Max(0, p - activeRegistrations) : null;
}
