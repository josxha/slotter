using System.Linq.Expressions;
using Slotter.Bookables;

namespace Slotter.Bookings;

/// <summary>
/// A booking of one resource for one interval. <see cref="Start"/> and <see cref="End"/> are local wall-clock times
/// of the installation time zone (end exclusive); other timestamps are UTC unless noted.
/// </summary>
public class Booking
{
    public const int NoteMaxLength = 2000;
    public const int CultureMaxLength = 16;

    public int Id { get; set; }

    /// <summary>The user the booking is for. Null after the account was deleted with "keep owned data".</summary>
    public string? UserId { get; set; }

    /// <summary>The user who made the booking. Null after that account was deleted.</summary>
    public string? BookedById { get; set; }

    /// <summary>Local wall-clock time, installation time zone.</summary>
    public DateTime Start { get; set; }

    /// <summary>Local wall-clock time, installation time zone; exclusive.</summary>
    public DateTime End { get; set; }

    public string? Note { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Local wall-clock time at which <see cref="Start"/> was last set (creation or a change of the start). Decides whether a reminder is due.</summary>
    public DateTime ScheduledAt { get; set; }

    public bool SendReminder { get; set; } = true;

    /// <summary>UTC. Null while the reminder for the current start is not sent.</summary>
    public DateTime? ReminderSentAt { get; set; }

    /// <summary>UI culture of the request that created the booking; emails are rendered in it.</summary>
    public string Culture { get; set; } = "en";

    /// <summary>UTC. Null if not cancelled.</summary>
    public DateTime? CancelledAt { get; set; }

    public string? CancelledById { get; set; }

    /// <summary>UTC of the last change by staff; null if never changed. Also the version a change is checked against.</summary>
    public DateTime? ChangedAt { get; set; }

    public string? ChangedById { get; set; }

    /// <summary>The booked resource; its bookings are deleted with it.</summary>
    public int ResourceId { get; set; }

    /// <summary>Name of the resource at booking time.</summary>
    public string ResourceName { get; set; } = "";

    /// <summary>Translations of <see cref="ResourceName"/> at booking time, by culture.</summary>
    public Dictionary<string, string> ResourceNameTranslations { get; set; } = [];

    /// <summary>Price per hour at booking time: hourly prices of the resource and the selected option values.</summary>
    public decimal PricePerHour { get; set; }

    /// <summary>Price per day (24 hours) at booking time: daily prices of the resource and the selected option values.</summary>
    public decimal PricePerDay { get; set; }

    public List<BookingValue> Values { get; set; } = [];

    public List<BookingAttributeValue> Attributes { get; set; } = [];

    /// <summary>Answers to booking fields of the resources, asked when booking or as feedback.</summary>
    public List<BookingFieldValue> FieldValues { get; set; } = [];

    /// <summary>UTC. Null until the booking is completed.</summary>
    public DateTime? CompletedAt { get; set; }

    public string? CompletedById { get; set; }

    public bool IsCompleted => CompletedAt is not null;

    /// <summary>Set if the booking is a used instance of an event; it is then changed and cancelled only through the event.</summary>
    public int? EventId { get; set; }

    /// <summary>The budget the booking is charged to; null if the user pays themselves. See <see cref="Budgets.BudgetRules"/>.</summary>
    public int? BudgetId { get; set; }

    /// <summary>Purpose of the charge; set with <see cref="BudgetId"/>.</summary>
    public string? BudgetPurpose { get; set; }

    /// <summary>UTC time the booking became valid (see <see cref="Payments.PaymentConfirmation"/>); null while it awaits payment.</summary>
    public DateTime? ConfirmedAt { get; set; }

    /// <summary>UTC payment deadline; set when the booking was saved awaiting payment, kept after confirmation.</summary>
    public DateTime? PaymentDueAt { get; set; }

    public bool IsCancelled => CancelledAt is not null;

    /// <summary>Saved with an open amount and not paid yet; holds its instance until <see cref="PaymentDueAt"/>.</summary>
    public bool IsAwaitingPayment => Payments.PaymentConfirmation.IsAwaiting(CancelledAt, ConfirmedAt, PaymentDueAt);

    /// <summary>Cancelled by the system because it was not paid by <see cref="PaymentDueAt"/>.</summary>
    public bool ExpiredUnpaid => Payments.PaymentConfirmation.Expired(CancelledAt, CancelledById, ConfirmedAt, PaymentDueAt);

    public decimal Total => BookingPrice.For(PricePerHour, PricePerDay, Start, End);
}

/// <summary>A selected option value with snapshots of names and price. <see cref="ValueId"/> is null after the value was deleted.</summary>
public class BookingValue
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public int? ValueId { get; set; }

    public string OptionName { get; set; } = "";

    public string ValueName { get; set; } = "";

    /// <summary>Translations of <see cref="OptionName"/> at booking time, by culture.</summary>
    public Dictionary<string, string> OptionNameTranslations { get; set; } = [];

    /// <summary>Translations of <see cref="ValueName"/> at booking time, by culture.</summary>
    public Dictionary<string, string> ValueNameTranslations { get; set; } = [];

    /// <summary>Price per <see cref="PriceUnit"/>.</summary>
    public decimal Price { get; set; }

    public PriceUnit PriceUnit { get; set; }

    public PriceMode PriceMode { get; set; }
}

/// <summary>
/// Value of a booking attribute with the label in the booking's culture. <see cref="Value"/> is the entered text,
/// <c>true</c>/<c>false</c> for checkboxes or the choice value; <see cref="ValueLabel"/> is the choice label for selects.
/// </summary>
public class BookingAttributeValue
{
    public int BookingId { get; set; }

    public string Key { get; set; } = "";

    /// <summary>Position of the definition in configuration at booking time; sort order for display.</summary>
    public int Position { get; set; }

    public string Label { get; set; } = "";

    public BookingAttributeType Type { get; set; }

    public string Value { get; set; } = "";

    public string? ValueLabel { get; set; }
}

public static class BookingPrice
{
    public const int MinutesPerDay = 1440;

    /// <summary>
    /// Query form of <see cref="Booking.Total"/> &gt; 0: the total rounds to at least 0.01, i.e. (price per hour × 24 +
    /// price per day) × minutes ≥ 0.005 × 1440. The small margin absorbs floating-point error at exactly 0.005.
    /// </summary>
    public static readonly Expression<Func<Booking, bool>> HasTotal = b =>
        ((double)b.PricePerHour * 24 + (double)b.PricePerDay) * (b.End - b.Start).TotalMinutes >= 7.2 - 1e-9;

    /// <summary>
    /// Price per hour times the duration in hours plus price per day times the duration in days (24 hours), rounded once
    /// to 2 decimals.
    /// </summary>
    public static decimal For(decimal pricePerHour, decimal pricePerDay, DateTime start, DateTime end)
    {
        var minutes = (decimal)(end - start).TotalMinutes;
        return decimal.Round(pricePerHour * minutes / 60m + pricePerDay * minutes / MinutesPerDay, 2, MidpointRounding.AwayFromZero);
    }
}

public enum BookingChangeKind
{
    Created,
    Changed,
    Cancelled,

    /// <summary>Completed by staff; <see cref="BookingChange.Fields"/> holds their feedback.</summary>
    Completed,

    /// <summary>Feedback by the user the booking is for; <see cref="BookingChange.Fields"/> holds the old and new answers.</summary>
    Feedback,
}

/// <summary>
/// One entry of a booking's history. <see cref="Fields"/> holds the old and new lines of each changed field (only for
/// <see cref="BookingChangeKind.Changed"/>); see <see cref="BookingHistory"/> for the line format.
/// </summary>
public class BookingChange
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>The acting user. Null after that account was deleted.</summary>
    public string? ActorId { get; set; }

    public BookingChangeKind Kind { get; set; }

    public List<BookingFieldChange> Fields { get; set; } = [];
}

/// <param name="Field">One of <see cref="BookingFields"/>.</param>
public sealed record BookingFieldChange(string Field, IReadOnlyList<string> Before, IReadOnlyList<string> After);
