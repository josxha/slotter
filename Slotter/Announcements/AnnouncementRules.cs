namespace Slotter.Announcements;

public static class AnnouncementFields
{
    public const string Title = "Title";
    public const string Text = "Text";
    public const string VisibleUntil = "VisibleUntil";
    public const string Roles = "Roles";
    public const string ActiveDays = "ActiveDays";
    public const string General = "General";
}

/// <summary>Validation problem; UI text from resx <c>Ann_Issue_{Code}</c>.</summary>
public enum AnnouncementIssueCode
{
    TitleRequired,
    TitleTooLong,
    TextRequired,
    TextTooLong,
    UntilBeforeFrom,
    RolesRequired,
    ActiveDaysInvalid,
    NotFound,
    NotAllowed,
}

public sealed record AnnouncementIssue(AnnouncementIssueCode Code, string Field);

/// <summary>Validation, audience, visibility and order of announcements; free of EF Core and UI so it can be unit-tested.</summary>
public static class AnnouncementRules
{
    /// <summary>Days after its first day (or creation) an announcement is marked "New".</summary>
    public const int NewDays = 7;

    /// <summary>Trims the translations of title and text (line endings as in the text) and returns length problems at <c>Title:de</c>/<c>Text:de</c>.</summary>
    public static List<AnnouncementIssue> NormalizeTranslations(Announcement a, string contentLanguage)
    {
        var input = a.Translations.ToDictionary(p => p.Key, p => p.Value with { Description = p.Value.Description?.ReplaceLineEndings("\n") });
        var (clean, problems) = Localization.TranslationRules.Normalize(input, contentLanguage, Announcement.TitleMaxLength, Announcement.TextMaxLength);
        a.Translations = clean;
        return problems.Select(p => p.Field == Localization.TranslationRules.NameField
            ? new AnnouncementIssue(AnnouncementIssueCode.TitleTooLong, Localization.TranslationRules.Key(AnnouncementFields.Title, p.Culture))
            : new AnnouncementIssue(AnnouncementIssueCode.TextTooLong, Localization.TranslationRules.Key(AnnouncementFields.Text, p.Culture))).ToList();
    }

    /// <summary>Trims title and text, drops roles unless the audience is roles, and returns the problems.</summary>
    public static List<AnnouncementIssue> NormalizeAndValidate(Announcement a)
    {
        a.Title = a.Title.Trim();
        a.Text = a.Text.Trim().ReplaceLineEndings("\n");
        if (a.Audience != AnnouncementAudience.Roles)
        {
            a.Roles.Clear();
        }

        a.Roles = a.Roles.DistinctBy(r => r.RoleId).ToList();
        var issues = new List<AnnouncementIssue>();
        if (a.Title.Length == 0)
        {
            issues.Add(new(AnnouncementIssueCode.TitleRequired, AnnouncementFields.Title));
        }
        else if (a.Title.Length > Announcement.TitleMaxLength)
        {
            issues.Add(new(AnnouncementIssueCode.TitleTooLong, AnnouncementFields.Title));
        }

        if (a.Text.Length == 0)
        {
            issues.Add(new(AnnouncementIssueCode.TextRequired, AnnouncementFields.Text));
        }
        else if (a.Text.Length > Announcement.TextMaxLength)
        {
            issues.Add(new(AnnouncementIssueCode.TextTooLong, AnnouncementFields.Text));
        }

        if (a.VisibleFrom is { } from && a.VisibleUntil is { } until && until < from)
        {
            issues.Add(new(AnnouncementIssueCode.UntilBeforeFrom, AnnouncementFields.VisibleUntil));
        }

        if (a.Audience == AnnouncementAudience.Roles && a.Roles.Count == 0)
        {
            issues.Add(new(AnnouncementIssueCode.RolesRequired, AnnouncementFields.Roles));
        }

        return issues;
    }

    public const int MaxActiveDays = 3650;

    /// <summary>Problems of the email options of a new announcement.</summary>
    public static List<AnnouncementIssue> ValidateEmail(AnnouncementEmail email) =>
        email.ActiveDays is { } days && days is < 1 or > MaxActiveDays
            ? [new(AnnouncementIssueCode.ActiveDaysInvalid, AnnouncementFields.ActiveDays)]
            : [];

    /// <summary>First day the announcement counts from: its first day of visibility, else its creation day.</summary>
    public static DateOnly Since(Announcement a) => a.VisibleFrom ?? DateOnly.FromDateTime(a.CreatedAt);

    public static bool IsVisible(Announcement a, DateOnly today) =>
        Since(a) <= today && (a.VisibleUntil is not { } until || today <= until);

    public static bool IsExpired(Announcement a, DateOnly today) => a.VisibleUntil is { } until && until < today;

    public static bool IsNew(Announcement a, DateOnly today) => IsVisible(a, today) && today.DayNumber - Since(a).DayNumber <= NewDays;

    /// <summary>Whether <paramref name="a"/> applies to a viewer; <paramref name="roleIds"/> is null for visitors who are not signed in.</summary>
    public static bool AppliesTo(Announcement a, IReadOnlySet<string>? roleIds) => a.Audience switch
    {
        AnnouncementAudience.Everyone => true,
        AnnouncementAudience.SignedIn => roleIds is not null,
        _ => roleIds is not null && a.Roles.Any(r => roleIds.Contains(r.RoleId)),
    };

    /// <summary>Pinned first, then newest first by <see cref="Since"/>, then by id.</summary>
    public static IEnumerable<Announcement> Order(IEnumerable<Announcement> announcements) =>
        announcements.OrderByDescending(a => a.Pinned).ThenByDescending(Since).ThenByDescending(a => a.Id);
}
