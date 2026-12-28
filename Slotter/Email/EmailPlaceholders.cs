namespace Slotter.Email;

/// <summary>A placeholder <c>{Name}</c> of an email template. Description and example value come from resx
/// <c>EmailPlaceholder_{Name}</c> and <c>EmailPlaceholder_{Name}_Example</c>; <see cref="EmailPlaceholders.ProductName"/> and
/// <see cref="EmailPlaceholders.Logo"/> are filled by the renderer from the branding settings.
/// <paramref name="BodyOnly"/> placeholders are not allowed in the subject.</summary>
public sealed record EmailPlaceholder(string Name, bool Required = false, bool BodyOnly = false)
{
    public string Token => $"{{{Name}}}";
}

/// <summary>Email types grouped for display and the placeholders each type offers.</summary>
public static class EmailPlaceholders
{
    public const string RecipientName = "RecipientName";
    public const string ProductName = "ProductName";
    public const string Logo = "Logo";
    public const string UserName = "UserName";
    public const string Code = "Code";
    public const string Interval = "Interval";
    public const string Details = "Details";
    public const string EventName = "EventName";
    public const string Title = "Title";
    public const string Text = "Text";
    public const string Visible = "Visible";

    /// <summary>Groups for the template list; UI name from resx <c>EmailGroup_{Key}</c>.</summary>
    public static readonly IReadOnlyList<(string Key, IReadOnlyList<string> Types)> Groups =
    [
        ("Accounts", [EmailTypes.ConfirmEmail, EmailTypes.PasswordReset, EmailTypes.PasswordResetCode, EmailTypes.Invitation, EmailTypes.RegistrationAttempt]),
        ("Bookings", [EmailTypes.BookingConfirmation, EmailTypes.BookingConfirmed, EmailTypes.BookingReminder, EmailTypes.BookingChanged, EmailTypes.BookingCancelled,
            EmailTypes.BookingPaymentExpired]),
        ("Events", [EmailTypes.EventAssigned, EmailTypes.EventCancelled, EmailTypes.EventReminder,
            EmailTypes.EventRegistered, EmailTypes.EventRegistrationNotice, EmailTypes.EventRegistrationCancelledNotice,
            EmailTypes.EventRegistrationRemoved, EmailTypes.EventRegistrationEventCancelled, EmailTypes.WaitingListJoined,
            EmailTypes.WaitingListPlaceFree, EmailTypes.WaitingListEnded, EmailTypes.WaitingListRemoved, EmailTypes.EventRegistrationConfirmed,
            EmailTypes.EventRegistrationPaymentExpired]),
        ("Announcements", [EmailTypes.Announcement]),
    ];

    public static IEnumerable<string> AllTypes => Groups.SelectMany(g => g.Types);

    /// <summary>Placeholders of <paramref name="type"/>: the common ones first, then the type's own.</summary>
    public static IReadOnlyList<EmailPlaceholder> For(string type)
    {
        IEnumerable<EmailPlaceholder> own = type switch
        {
            EmailTypes.PasswordResetCode => [new(UserName), new(Code, Required: true)],
            EmailTypes.ConfirmEmail or EmailTypes.PasswordReset or EmailTypes.Invitation or EmailTypes.RegistrationAttempt => [new(UserName)],
            EmailTypes.Announcement => [new(Title), new(Text), new(Visible)],
            _ when GroupOf(type) == "Bookings" => [new(Interval), new(Details)],
            _ when GroupOf(type) == "Events" => [new(EventName), new(Interval), new(Details)],
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown email type."),
        };
        return [new(RecipientName), new(ProductName), new(Logo, BodyOnly: true), .. own];
    }

    /// <summary>Placeholders whose values come from the branding settings, not from the email or its examples.</summary>
    public static bool IsBranding(string name) => name is ProductName or Logo;

    public static string? GroupOf(string type) => Groups.FirstOrDefault(g => g.Types.Contains(type)).Key;

    public static bool IsType(string type) => AllTypes.Contains(type);

    /// <summary>URL segment of a type, e.g. <c>booking-confirmation</c>.</summary>
    public static string Slug(string type) =>
        string.Concat(type.Select((c, i) => char.IsUpper(c) && i > 0 ? $"-{char.ToLowerInvariant(c)}" : char.ToLowerInvariant(c).ToString()));

    public static string? TypeOfSlug(string slug) => AllTypes.FirstOrDefault(t => Slug(t) == slug);
}
