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

    public const int MaxDevices = 20;
    public const int DeviceMaxLength = 200;

    /// <summary>The booked resource; its bookings are deleted with it. Null only for a loan without a resource.</summary>
    public int? ResourceId { get; set; }

    /// <summary>Name of the resource at booking time.</summary>
    public string ResourceName { get; set; } = "";

    /// <summary>Translations of <see cref="ResourceName"/> at booking time, by culture.</summary>
    public Dictionary<string, string> ResourceNameTranslations { get; set; } = [];

    /// <summary>Price per hour at booking time: hourly prices of the resource and the selected option values.</summary>
    public decimal PricePerHour { get; set; }

    /// <summary>Price per day (24 hours) at booking time: daily prices of the resource and the selected option values.</summary>
    public decimal PricePerDay { get; set; }

    /// <summary>Price per week (7 days) at booking time: weekly prices of the resource and the selected option values.</summary>
    public decimal PricePerWeek { get; set; }

    /// <summary>Price entered by staff for a loan without a resource; null = free. Extensions add to it.</summary>
    public decimal? ManualPrice { get; set; }

    /// <summary>The booking is a loan (spec lending): its resource was lendable when it was created, or it has no resource.</summary>
    public bool IsLoan { get; set; }

    /// <summary>Further devices of a loan, as free text. Stored as JSON.</summary>
    public List<string> Devices { get; set; } = [];

    /// <summary>UTC. Set when a loan is handed over.</summary>
    public DateTime? HandedOverAt { get; set; }

    public string? HandedOverById { get; set; }

    /// <summary>Local wall-clock time a loan was returned (completed); the resource is free from then on, the price stays.</summary>
    public DateTime? ReturnedAt { get; set; }

    /// <summary>Late fee added when an overdue loan was returned; 0 if none or waived.</summary>
    public decimal LateFee { get; set; }

    /// <summary>UTC. Set when the email "loan overdue" was sent.</summary>
    public DateTime? OverdueNoticeSentAt { get; set; }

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

    public bool IsCancelled => CancelledAt is not null;

    public PriceRates Rates => new(PricePerHour, PricePerDay, PricePerWeek);

    /// <summary>Price of the interval at the stored rates, plus a manual price and a late fee.</summary>
    public decimal Total => BookingPrice.For(Rates, Start, End) + (ManualPrice ?? 0m) + LateFee;

    /// <summary>End until which the booking takes its resource: the return of a loan returned early, otherwise <see cref="End"/>.</summary>
    public DateTime OccupiedEnd => ReturnedAt is { } returned && returned < End ? returned : End;

    /// <summary>Query form of <see cref="OccupiedEnd"/>.</summary>
    public static readonly Expression<Func<Booking, DateTime>> OccupiedEndExpression =
        b => b.ReturnedAt != null && b.ReturnedAt < b.End ? b.ReturnedAt.Value : b.End;

    /// <summary>State of a loan at local time <paramref name="now"/>; null if the booking is not a loan.</summary>
    public LoanState? LoanStateAt(DateTime now) => !IsLoan ? null : this switch
    {
        { IsCancelled: true } => LoanState.Cancelled,
        { IsCompleted: true } => LoanState.Returned,
        { HandedOverAt: null } => now < End ? LoanState.Reserved : LoanState.NotPickedUp,
        _ => now < End ? LoanState.Lent : LoanState.Overdue,
    };
}

/// <summary>State of a loan (spec lending, "Loan states").</summary>
public enum LoanState
{
    Reserved,
    NotPickedUp,
    Lent,
    Overdue,
    Returned,
    Cancelled,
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
    public const int MinutesPerWeek = 7 * MinutesPerDay;

    /// <summary>
    /// Query form of <see cref="Booking.Total"/> &gt; 0: the total rounds to at least 0.01, i.e. (price per hour × 24 +
    /// price per day) × minutes ≥ 0.005 × 1440. The small margin absorbs floating-point error at exactly 0.005.
    /// </summary>
    public static readonly Expression<Func<Booking, bool>> HasTotal = b =>
        ((double)b.PricePerHour * 24 + (double)b.PricePerDay + (double)b.PricePerWeek / 7) * (b.End - b.Start).TotalMinutes >= 7.2 - 1e-9
        || (b.ManualPrice ?? 0m) + b.LateFee >= 0.01m;

    /// <summary>
    /// Price per hour times the duration in hours plus price per day times the duration in days (24 hours), rounded once
    /// to 2 decimals.
    /// </summary>
    public static decimal For(decimal pricePerHour, decimal pricePerDay, DateTime start, DateTime end) =>
        For(new PriceRates(pricePerHour, pricePerDay), start, end);

    /// <summary>As <see cref="For(decimal, decimal, DateTime, DateTime)"/>, plus the price per week times the duration in weeks (7 days).</summary>
    public static decimal For(PriceRates rates, DateTime start, DateTime end)
    {
        var minutes = (decimal)(end - start).TotalMinutes;
        return decimal.Round(rates.PerHour * minutes / 60m + rates.PerDay * minutes / MinutesPerDay + rates.PerWeek * minutes / MinutesPerWeek, 2,
            MidpointRounding.AwayFromZero);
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

    /// <summary>A loan was handed over; <see cref="BookingChange.Fields"/> holds the hand-over answers.</summary>
    HandedOver,

    /// <summary>A loan was extended; <see cref="BookingChange.Fields"/> holds the old and new end and total.</summary>
    Extended,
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
