using Slotter.Bookables;

namespace Slotter.Bookings;

/// <summary>
/// A booking of one or more resources for one interval. <see cref="Start"/> and <see cref="End"/> are local wall-clock times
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

    public List<BookingItem> Items { get; set; } = [];

    public List<BookingAttributeValue> Attributes { get; set; } = [];

    /// <summary>Answers to booking fields of the resources, asked when booking or as feedback.</summary>
    public List<BookingFieldValue> FieldValues { get; set; } = [];

    /// <summary>UTC. Null until the booking is completed.</summary>
    public DateTime? CompletedAt { get; set; }

    public string? CompletedById { get; set; }

    public bool IsCompleted => CompletedAt is not null;

    /// <summary>Set if the booking is a used instance of an event; it is then changed and cancelled only through the event.</summary>
    public int? EventId { get; set; }

    public bool IsCancelled => CancelledAt is not null;

    /// <summary>Sum of the item prices.</summary>
    public decimal Total => Items.Sum(i => BookingPrice.For(i.PricePerHour, Start, End));
}

/// <summary>One booked resource with snapshots of its name and price per hour at booking time.</summary>
public class BookingItem
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public int ResourceId { get; set; }

    public string ResourceName { get; set; } = "";

    public decimal PricePerHour { get; set; }

    public List<BookingItemValue> Values { get; set; } = [];
}

/// <summary>A selected option value with snapshots of names and price. <see cref="ValueId"/> is null after the value was deleted.</summary>
public class BookingItemValue
{
    public int Id { get; set; }

    public int BookingItemId { get; set; }

    public int? ValueId { get; set; }

    public string OptionName { get; set; } = "";

    public string ValueName { get; set; } = "";

    public decimal PricePerHour { get; set; }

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
    /// <summary>Price per hour times the duration in hours, rounded to 2 decimals.</summary>
    public static decimal For(decimal pricePerHour, DateTime start, DateTime end) =>
        decimal.Round(pricePerHour * (decimal)(end - start).TotalMinutes / 60m, 2, MidpointRounding.AwayFromZero);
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
