using Slotter.Time;
using Slotter.Bookables;
using Slotter.Localization;

namespace Slotter.Events;

public enum EventStatus
{
    Scheduled,
    Cancelled,
}

/// <summary>How an event occupies a resource: used instances become bookings, blocked instances a blocked time.</summary>
public enum EventResourceMode
{
    Use,
    Block,
}

/// <summary>
/// An event such as an introduction or a workshop. <see cref="Start"/> and <see cref="End"/> are local wall-clock times of the
/// installation time zone (end exclusive); other timestamps are UTC.
/// </summary>
public class Event : ITranslatable
{
    /// <summary>Equals the blocked time reason limit: the name is the reason of the event's blocked times.</summary>
    public const int NameMaxLength = BlockedTimes.BlockedTime.ReasonMaxLength;
    public const int DescriptionMaxLength = 4000;
    public const int CancellationReasonMaxLength = 500;
    public const int MaxPlaces = 999;
    public const int MaxInstances = 99;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Translations into languages other than the content language (see <see cref="ITranslatable"/>).</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    /// <summary>Null = no number of places set.</summary>
    public int? Places { get; set; }

    /// <summary>Fee per participant in <c>App:Currency</c>; null = free. Charged by registration, not by this feature.</summary>
    public decimal? Fee { get; set; }

    /// <summary>Budget the event's bookings are charged to and its paid fees flow into (spec budgets, "Events on a budget").</summary>
    public int? BudgetId { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? ResponsibleUserId { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>UTC of the last save; the version a change is checked against.</summary>
    public DateTime ChangedAt { get; set; }

    public EventStatus Status { get; set; }

    public DateTime? CancelledAt { get; set; }

    public string? CancelledById { get; set; }

    /// <summary>Null for an automatic cancellation (<see cref="CancelledAutomatically"/>): its reason is a fixed, localized text.</summary>
    public string? CancellationReason { get; set; }

    /// <summary>Cancelled by the system because the minimum number of participants was not reached; no acting user.</summary>
    public bool CancelledAutomatically { get; set; }

    /// <summary>Minimum number of participants; null = none. Only with registration on (see <see cref="EventMinimum"/>).</summary>
    public int? MinimumParticipants { get; set; }

    /// <summary>Amount of the deadline before the start; set together with <see cref="MinimumParticipants"/>.</summary>
    public int? MinimumLeadAmount { get; set; }

    public TimeUnit? MinimumLeadUnit { get; set; }

    /// <summary>UTC when the minimum was found reached at the deadline; the event is not checked again.</summary>
    public DateTime? MinimumCheckedAt { get; set; }

    /// <summary>
    /// Free places last announced to the waiting list (<see cref="EventRegistrationRules.UnlimitedPlaces"/> without places); null = 0.
    /// The waiting list is notified when the free places rise above it (see <see cref="EventRegistrationService.ProcessAsync"/>).
    /// </summary>
    public int? AnnouncedFreePlaces { get; set; }

    public EventLead? MinimumLead => MinimumLeadAmount is { } amount && MinimumLeadUnit is { } unit ? new EventLead(amount, unit) : null;

    public List<EventResource> Resources { get; set; } = [];

    /// <summary>Users can register only while this is on.</summary>
    public bool RegistrationEnabled { get; set; }

    public EventRegistrationAccess RegistrationAccess { get; set; }

    /// <summary>Roles whose holders may register if <see cref="RegistrationAccess"/> is <see cref="EventRegistrationAccess.Roles"/>.</summary>
    public List<EventRegistrationRole> RegistrationRoles { get; set; } = [];

    /// <summary>Roles a participant gets when marked completed. Removed when the role is deleted.</summary>
    public List<EventCompletionRole> CompletionRoles { get; set; } = [];

    public List<EventQuestion> Questions { get; set; } = [];
}

public enum EventRegistrationAccess
{
    AllUsers,
    Roles,
}

public class EventRegistrationRole
{
    public int EventId { get; set; }

    public string RoleId { get; set; } = "";
}

public class EventCompletionRole
{
    public int EventId { get; set; }

    public string RoleId { get; set; } = "";
}

/// <summary>A question participants answer when registering; checked like a booking attribute (see <see cref="EventQuestions"/>).</summary>
public class EventQuestion
{
    public const int MaxCount = 10;
    public const int LabelMaxLength = 200;
    public const int MaxTextLength = 1000;
    public const int MaxChoices = 20;
    public const int UrlMaxLength = 2000;

    public int Id { get; set; }

    public int EventId { get; set; }

    /// <summary>1-based order on the form.</summary>
    public int Position { get; set; }

    public string Label { get; set; } = "";

    public Bookings.BookingAttributeType Type { get; set; }

    public bool Required { get; set; }

    /// <summary>For <see cref="Bookings.BookingAttributeType.Text"/>.</summary>
    public int MaxLength { get; set; } = Bookings.BookingAttributeDefinition.DefaultMaxLength;

    /// <summary>For <see cref="Bookings.BookingAttributeType.Select"/>; the choice text is also the stored value. Stored as JSON.</summary>
    public List<string> Choices { get; set; } = [];

    public string? Url { get; set; }
}

public enum EventRegistrationStatus
{
    Registered,
    Cancelled,

    /// <summary>On the waiting list, notified of free places; <see cref="EventRegistration.RegisteredAt"/> is the time of joining.</summary>
    Waiting,

    /// <summary>A waiting-list entry that was left, removed or ended; cancellation fields say by whom and why.</summary>
    WaitingEnded,
}

/// <summary>
/// A user's registration for an event; one row per user and event, reused when the user registers again. Not a booking: it occupies no
/// resource. Timestamps are UTC unless noted.
/// </summary>
public class EventRegistration
{
    public const int CultureMaxLength = Bookings.Booking.CultureMaxLength;
    public const int ReasonMaxLength = Event.CancellationReasonMaxLength;

    public int Id { get; set; }

    public int EventId { get; set; }

    public Event? Event { get; set; }

    /// <summary>Null after the registration was anonymized (account deleted or data cleanup).</summary>
    public string? UserId { get; set; }

    public DateTime RegisteredAt { get; set; }

    /// <summary>Local wall-clock time at which the current event start became known to the registration; decides whether a reminder is due.</summary>
    public DateTime ScheduledAt { get; set; }

    public EventRegistrationStatus Status { get; set; }

    public DateTime? CancelledAt { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? CancelledById { get; set; }

    public string? CancellationReason { get; set; }

    /// <summary>The event's fee at registration time; null = free.</summary>
    public decimal? Fee { get; set; }

    /// <summary>UI culture of the registering request; confirmation and reminder are rendered in it.</summary>
    public string Culture { get; set; } = "en";

    public bool SendReminder { get; set; } = true;

    /// <summary>Null while the reminder for the current start is not sent.</summary>
    public DateTime? ReminderSentAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public string? CompletedById { get; set; }

    /// <summary>Answers with the question labels at registration time, in question order; stored as JSON.</summary>
    public List<EventAnswer> Answers { get; set; } = [];

    /// <summary>
    /// The budget the fee is charged to (registered) or reserved on (waiting); null if the user pays themselves.
    /// See <see cref="Budgets.BudgetRules"/>.
    /// </summary>
    public int? BudgetId { get; set; }

    /// <summary>Purpose of the charge; set with <see cref="BudgetId"/>.</summary>
    public string? BudgetPurpose { get; set; }

    /// <summary>UTC time the registration became valid (see <see cref="Payments.PaymentConfirmation"/>); null while it awaits payment.</summary>
    public DateTime? ConfirmedAt { get; set; }

    /// <summary>UTC payment deadline; set when the registration was saved awaiting payment, kept after confirmation.</summary>
    public DateTime? PaymentDueAt { get; set; }

    /// <summary>Registered with an open fee and not paid yet; holds its place until <see cref="PaymentDueAt"/>.</summary>
    public bool IsAwaitingPayment =>
        Status == EventRegistrationStatus.Registered && Payments.PaymentConfirmation.IsAwaiting(CancelledAt, ConfirmedAt, PaymentDueAt);

    /// <summary>Cancelled by the system because it was not paid by <see cref="PaymentDueAt"/>.</summary>
    public bool ExpiredUnpaid =>
        Status == EventRegistrationStatus.Cancelled && Payments.PaymentConfirmation.Expired(CancelledAt, CancelledById, ConfirmedAt, PaymentDueAt);
}

/// <summary>An answer: <see cref="Value"/> is the text, <c>true</c>/<c>false</c> or the choice.</summary>
public sealed record EventAnswer(string Label, Bookings.BookingAttributeType Type, string Value);

public class EventResource
{
    public int EventId { get; set; }

    public int ResourceId { get; set; }

    public Resource? Resource { get; set; }

    public EventResourceMode Mode { get; set; }

    /// <summary>Used or blocked instances; null = all.</summary>
    public int? Instances { get; set; }
}

public enum EventChangeKind
{
    Created,
    Changed,
    Cancelled,

    /// <summary>Cancelled by the system: the minimum number of participants was not reached.</summary>
    AutoCancelled,
}

/// <summary>
/// One entry of an event's history. <see cref="Fields"/> holds the old and new lines of each changed field for
/// <see cref="EventChangeKind.Changed"/> and the reason for <see cref="EventChangeKind.Cancelled"/>; see <see cref="EventHistory"/>.
/// </summary>
public class EventChange
{
    public int Id { get; set; }

    public int EventId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>The acting user. Null after that account was deleted.</summary>
    public string? ActorId { get; set; }

    public EventChangeKind Kind { get; set; }

    public List<EventFieldChange> Fields { get; set; } = [];
}

/// <param name="Field">One of <see cref="EventHistory.Fields"/>.</param>
public sealed record EventFieldChange(string Field, IReadOnlyList<string> Before, IReadOnlyList<string> After);
