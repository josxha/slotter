namespace Slotter.EventLog;

public enum EventLevel
{
    Information,
    Warning,
    Error,
}

public enum EventCategory
{
    Authentication,
    Roles,
    OpeningHours,
    Resources,
    System,
    Email,
    Bookings,
    Announcements,
    Budgets,
    Wiki,
    Wallets,
    Projects,
    Quizzes,
}

/// <summary>Type of the object an event is about. Stored as text.</summary>
public static class SubjectTypes
{
    public const string User = "User";
    public const string Role = "Role";
    public const string OpeningHoursSchedule = "OpeningHoursSchedule";
    public const string Resource = "Resource";
    public const string ResourceGroup = "ResourceGroup";
    public const string ResourceOption = "ResourceOption";
    public const string BookingField = "BookingField";
    public const string EmailAddress = "EmailAddress";
    public const string Booking = "Booking";
    public const string BlockedTime = "BlockedTime";
    public const string Event = "Event";
    public const string EventTemplate = "EventTemplate";
    public const string Announcement = "Announcement";
    public const string EmailTemplate = "EmailTemplate";
    public const string Budget = "Budget";
    public const string WikiPage = "WikiPage";
    public const string Project = "Project";
    public const string QuestionPool = "QuestionPool";
    public const string QuizQuestion = "QuizQuestion";
    public const string Quiz = "Quiz";
}

/// <summary>
/// One business event. Names are snapshots at the time of the event; there are no foreign keys,
/// so entries survive deletion of users, roles and schedules.
/// </summary>
public sealed class EventLogEntry
{
    public const int TypeMaxLength = 64;
    public const int NameMaxLength = 256;
    public const int IdMaxLength = 64;
    public const int RequestIdMaxLength = 128;
    public const int DetailValueMaxLength = 256;

    public long Id { get; set; }

    /// <summary>UTC.</summary>
    public DateTime OccurredAt { get; set; }

    public EventLevel Level { get; set; }

    public EventCategory Category { get; set; }

    /// <summary>One of <see cref="EventTypes"/> within <see cref="Category"/>.</summary>
    public string Type { get; set; } = "";

    public string? ActorUserId { get; set; }

    public string? ActorName { get; set; }

    /// <summary>One of <see cref="SubjectTypes"/>.</summary>
    public string? SubjectType { get; set; }

    public string? SubjectId { get; set; }

    public string? SubjectName { get; set; }

    /// <summary>Type-specific values; keys are <see cref="EventDetailKeys"/>.</summary>
    public Dictionary<string, string> Details { get; set; } = [];

    public string? RequestId { get; set; }
}
