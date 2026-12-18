namespace Slotter.Bookings;

/// <summary>When a booking field is asked.</summary>
public enum BookingFieldPhase
{
    /// <summary>When the booking is created or changed.</summary>
    Booking,

    /// <summary>After the end of the booking, as feedback on the state of the resource.</summary>
    Feedback,
}

/// <summary>Who answers a feedback field.</summary>
public enum BookingFieldFilledBy
{
    /// <summary>The user the booking is for.</summary>
    User,

    /// <summary>Holders of "Complete bookings" when they complete the booking.</summary>
    Staff,

    /// <summary>Both, each with a separate answer.</summary>
    Both,

    /// <summary>One shared answer, given by the user or by staff; required only at completion.</summary>
    Either,
}

/// <summary>Side that gave a stored answer.</summary>
public enum BookingFieldGiver
{
    User,
    Staff,
}

/// <summary>
/// A field of a resource (<see cref="ResourceId"/>) or a resource group (<see cref="ResourceGroupId"/>); exactly one is set. Checked like a
/// booking attribute (see <see cref="BookingFieldRules.Definition"/>).
/// </summary>
public class BookingField
{
    public const int MaxCount = 20;
    public const int LabelMaxLength = 200;
    public const int MaxTextLength = 1000;
    public const int MaxChoices = 20;
    public const int MaxChecklistItems = 30;
    public const int UrlMaxLength = 2000;

    public int Id { get; set; }

    public int? ResourceId { get; set; }

    public int? ResourceGroupId { get; set; }

    /// <summary>1-based order on the form.</summary>
    public int Position { get; set; }

    public string Label { get; set; } = "";

    public BookingAttributeType Type { get; set; } = BookingAttributeType.Text;

    /// <summary>Never set for <see cref="BookingAttributeType.Checklist"/>: unchecked items are missing parts, not a missing answer.</summary>
    public bool Required { get; set; }

    /// <summary>For <see cref="BookingAttributeType.Text"/>.</summary>
    public int MaxLength { get; set; } = BookingAttributeDefinition.DefaultMaxLength;

    /// <summary>Choices of a select or items of a checklist; the text is also the stored value. Stored as JSON.</summary>
    public List<string> Choices { get; set; } = [];

    public string? Url { get; set; }

    public BookingFieldPhase Phase { get; set; }

    /// <summary>Only for <see cref="BookingFieldPhase.Feedback"/>.</summary>
    public BookingFieldFilledBy FilledBy { get; set; }

    /// <summary>Unsaved copy for "copy as new".</summary>
    public BookingField CopyAsNew() => new()
    {
        Position = Position,
        Label = Label,
        Type = Type,
        Required = Required,
        MaxLength = MaxLength,
        Choices = [.. Choices],
        Url = Url,
        Phase = Phase,
        FilledBy = FilledBy,
    };
}

/// <summary>
/// An answer to a <see cref="BookingField"/> with label and type at answering time, so it outlives changes of the field. <see cref="Value"/> is
/// the text, <c>true</c>/<c>false</c> or the choice; for a checklist the checked items as JSON array, with all items in <see cref="Items"/>.
/// A field for both sides has up to two answers, one per <see cref="GivenBy"/>; a field for either side has one, given by the side that last
/// changed it.
/// </summary>
public class BookingFieldValue
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    /// <summary>Null after the field was deleted.</summary>
    public int? FieldId { get; set; }

    /// <summary>Order among the fields of the booking at answering time.</summary>
    public int Position { get; set; }

    public string Label { get; set; } = "";

    public BookingAttributeType Type { get; set; }

    public string Value { get; set; } = "";

    /// <summary>For a checklist: all items at answering time. Stored as JSON.</summary>
    public List<string> Items { get; set; } = [];

    public BookingFieldPhase Phase { get; set; }

    /// <summary>Of the field at answering time; "both" and "either" show who gave the answer.</summary>
    public BookingFieldFilledBy FilledBy { get; set; }

    public BookingFieldGiver GivenBy { get; set; }

    /// <summary>The user who answered. Null after that account was deleted.</summary>
    public string? GivenById { get; set; }
}
