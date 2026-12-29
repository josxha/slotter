using Slotter.Bookables;

namespace Slotter.Bookings;

/// <summary>Reason a booking request, change or cancellation is rejected. UI text from resx <c>Booking_Problem_{name}</c>.</summary>
public enum BookingProblemCode
{
    ResourceNotFound,

    /// <summary>A resource rule is violated; see <see cref="BookingProblem.Issue"/>.</summary>
    ResourceRule,
    NoteTooLong,
    StartInPast,

    /// <summary>
    /// The start lies beyond the booking horizon; <see cref="BookingProblem.From"/> is the latest start, <see cref="BookingProblem.Count"/>
    /// the horizon in minutes. A warning for holders of "Ignore booking horizon".
    /// </summary>
    BeyondHorizon,
    AttributeRequired,
    AttributeInvalid,
    AttributeTooLong,

    /// <summary>No instance free; <see cref="BookingProblem.From"/>–<see cref="BookingProblem.To"/> spans the conflicting bookings.</summary>
    Conflict,

    /// <summary>
    /// No instance free once the buffers count; <see cref="BookingProblem.From"/>–<see cref="BookingProblem.To"/> spans the conflicting
    /// bookings. <see cref="BookingProblem.Until"/> is the end of their buffer after, or, if the new booking ends before them,
    /// <see cref="BookingProblem.BufferFrom"/> is the start of their buffer before. A warning for holders of "Ignore buffer times".
    /// </summary>
    BufferConflict,

    /// <summary>
    /// A blocked time takes the last instance; <see cref="BookingProblem.From"/>–<see cref="BookingProblem.To"/> is its period,
    /// <see cref="BookingProblem.Reason"/> its reason.
    /// </summary>
    Blocked,

    /// <summary>Like <see cref="Blocked"/> for a blocked time without end (<see cref="BookingProblem.To"/> is null).</summary>
    BlockedOpenEnd,

    /// <summary>
    /// An event uses the last instance; <see cref="BookingProblem.From"/>–<see cref="BookingProblem.To"/> is its period,
    /// <see cref="BookingProblem.Reason"/> its name.
    /// </summary>
    UsedByEvent,

    /// <summary>The booking belongs to an event and is changed and cancelled only through it.</summary>
    BelongsToEvent,
    UserNotFound,

    /// <summary>A new booking for another user whose account is deactivated.</summary>
    UserDeactivated,
    BookingNotFound,

    /// <summary>Only bookings with a total above 0 have a payment status.</summary>
    NoPayment,
    NotAllowed,
    OwnBookingCannotBeChanged,
    Cancelled,

    /// <summary>Another user changed the booking after the form was opened.</summary>
    ChangedMeanwhile,
    Ended,

    /// <summary>The self-cancellation deadline passed; <see cref="BookingProblem.From"/> is the last moment.</summary>
    CancellationDeadlinePassed,
    SelfCancellationDisabled,

    /// <summary>Completion or feedback before the end of the booking.</summary>
    NotEnded,
    AlreadyCompleted,

    /// <summary>A budget was chosen without a purpose.</summary>
    PurposeRequired,
    PurposeTooLong,

    /// <summary>Only bookings with a total above 0 can be charged to a budget.</summary>
    NotChargeable,

    /// <summary>The user may not charge the budget for this start; <see cref="BookingProblem.Reason"/> is the budget name.</summary>
    BudgetNotAvailable,

    /// <summary>
    /// The budget's remaining amount does not cover the total; <see cref="BookingProblem.Reason"/> is the budget name,
    /// <see cref="BookingProblem.Amount"/> the remaining amount.
    /// </summary>
    BudgetExceeded,

    /// <summary>The payment status of a charged booking follows its budget.</summary>
    ChargedToBudget,

    /// <summary>The wallet is empty; <see cref="BookingProblem.Amount"/> is the balance.</summary>
    WalletBalanceTooLow,

    /// <summary>Paying from the wallet: the booking is already paid.</summary>
    AlreadyPaid,

    /// <summary>Refunding manual payments: only cancelled bookings.</summary>
    NotCancelled,

    /// <summary>Refunding manual payments: none left (none made, or already refunded).</summary>
    NothingToRefund,

    /// <summary>Payment details longer than <see cref="Payments.Payment.DetailsMaxLength"/>.</summary>
    PaymentDetailsTooLong,

    /// <summary>A loan action on a booking that is not a loan.</summary>
    NotALoan,

    /// <summary>Cancelling a loan that was handed over.</summary>
    LoanHandedOver,

    /// <summary>Handing over a loan before the local day of its start.</summary>
    LoanStartsLater,

    /// <summary>Handing over a loan that is already lent or returned.</summary>
    AlreadyHandedOver,

    /// <summary>Returning (completing) a loan that was not handed over.</summary>
    NotHandedOver,

    /// <summary>Extending a loan at or after its end.</summary>
    LoanEnded,

    /// <summary>A changed booking would move a loan to a resource that is not lendable, or a booking that is no loan to a lendable one.</summary>
    LoanResourceMismatch,

    /// <summary>An extension whose new end is not after the current end.</summary>
    EndNotLater,

    /// <summary>More devices than <see cref="Booking.MaxDevices"/>; <see cref="BookingProblem.Count"/> is the maximum.</summary>
    DevicesTooMany,

    /// <summary>A device longer than <see cref="Booking.DeviceMaxLength"/>; <see cref="BookingProblem.Count"/> is the maximum.</summary>
    DeviceTooLong,

    /// <summary>A loan without a resource without devices.</summary>
    DevicesRequired,

    /// <summary>A manual price or added amount below 0 or with more than 2 decimals.</summary>
    PriceInvalid,

    /// <summary>The chosen payment does not cover the added amount of an extension.</summary>
    ExtensionNotPaid,
}

/// <summary>
/// One problem. <see cref="Resource"/> names the resource for resource problems, <see cref="Field"/> is one of <see cref="BookingFields"/>
/// or empty for the whole booking.
/// </summary>
public sealed record BookingProblem(
    BookingProblemCode Code,
    string? Resource = null,
    BookingIssue? Issue = null,
    string Field = BookingFields.General,
    DateTime? From = null,
    DateTime? To = null,
    int? Count = null,
    string? Reason = null,
    DateTime? Until = null,
    DateTime? BufferFrom = null,
    decimal? Amount = null);

public static class BookingFields
{
    public const string General = "";
    public const string Resource = "Resource";

    /// <summary>Field of history entries written while a booking could have several resources; shown like <see cref="Resource"/>.</summary>
    public const string LegacyResources = "Resources";
    public const string Interval = "Interval";
    public const string Note = "Note";
    public const string Attributes = "Attributes";
    public const string Reminder = "Reminder";
    public const string Payment = "Payment";

    /// <summary>The budget a booking is charged to (history: budget name), and the purpose of the charge.</summary>
    public const string Budget = "Budget";
    public const string BudgetPurpose = "BudgetPurpose";

    /// <summary>History: amount paid from the wallet, amount paid manually (invariant, 2 decimals) and the payment details.</summary>
    public const string PaymentWallet = "PaymentWallet";
    public const string PaymentManual = "PaymentManual";
    public const string PaymentDetails = "PaymentDetails";
    public const string AttributePrefix = "Attribute:";

    /// <summary>History field of feedback answers.</summary>
    public const string Feedback = "Feedback";

    /// <summary>History field of hand-over answers.</summary>
    public const string HandOver = "HandOver";

    /// <summary>Free-text devices of a loan (history: one line per device).</summary>
    public const string Devices = "Devices";

    /// <summary>Price of a loan without a resource (history: amount, invariant, 2 decimals).</summary>
    public const string Price = "Price";

    /// <summary>Late fee of a returned loan (history: amount, invariant, 2 decimals).</summary>
    public const string LateFee = "LateFee";

    public static string Attribute(string key) => AttributePrefix + key;
}

/// <summary>
/// Outcome of a create, change or cancel. Empty <see cref="Problems"/> = success. <see cref="Warnings"/>: violated rules the booking
/// user may override (buffers, minimum duration); they do not prevent saving.
/// </summary>
public sealed record BookingResult(IReadOnlyList<BookingProblem> Problems, int? Id = null, IReadOnlyList<BookingProblem>? Warnings = null)
{
    public bool Succeeded => Problems.Count == 0;

    public IReadOnlyList<BookingProblem> Warnings { get; init; } = Warnings ?? [];

    public static BookingResult Fail(BookingProblemCode code) => new([new BookingProblem(code)]);

    public static BookingResult Fail(BookingProblem problem) => new([problem]);
}
