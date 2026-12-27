namespace Slotter.Announcements;

/// <summary>Who an announcement applies to.</summary>
public enum AnnouncementAudience
{
    /// <summary>Everyone, also visitors who are not signed in.</summary>
    Everyone,

    /// <summary>All signed-in users.</summary>
    SignedIn,

    /// <summary>Holders of one of <see cref="Announcement.Roles"/>; nobody if none is left.</summary>
    Roles,
}

/// <summary>A note shown on the home page, e.g. "Closed on Friday".</summary>
public class Announcement : Localization.ITranslatable
{
    public const int TitleMaxLength = 200;
    public const int TextMaxLength = 4000;

    public int Id { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Plain text; line breaks are kept.</summary>
    public string Text { get; set; } = "";

    /// <summary>Translations into languages other than the content language (see <see cref="Localization.ITranslatable"/>).</summary>
    public Dictionary<string, Localization.ContentTranslation> Translations { get; set; } = [];

    string Localization.ITranslatable.Name => Title;

    string? Localization.ITranslatable.Description => Text;

    /// <summary>First day shown (local); null = from creation.</summary>
    public DateOnly? VisibleFrom { get; set; }

    /// <summary>Last day shown (local, inclusive); null = until deleted.</summary>
    public DateOnly? VisibleUntil { get; set; }

    /// <summary>Shown before unpinned announcements.</summary>
    public bool Pinned { get; set; }

    public AnnouncementAudience Audience { get; set; } = AnnouncementAudience.SignedIn;

    /// <summary>Local creation time.</summary>
    public DateTime CreatedAt { get; set; }

    public List<AnnouncementRole> Roles { get; set; } = [];

    /// <summary>UTC time the announcement was sent by email; null = not sent.</summary>
    public DateTime? EmailSentAt { get; set; }

    /// <summary>Accounts the email was sent to; set with <see cref="EmailSentAt"/>.</summary>
    public int? EmailRecipients { get; set; }

    /// <summary>Unsaved copy with all values; roles are copied by id.</summary>
    public Announcement CopyAsNew(string title, Func<string, string>? renameTranslation = null) => new()
    {
        Title = title,
        Text = Text,
        Translations = Localization.Localized.CopyRenamed(Translations, renameTranslation ?? (n => n)),
        VisibleFrom = VisibleFrom,
        VisibleUntil = VisibleUntil,
        Pinned = Pinned,
        Audience = Audience,
        Roles = Roles.Select(r => new AnnouncementRole { RoleId = r.RoleId }).ToList(),
    };
}

public class AnnouncementRole
{
    public int AnnouncementId { get; set; }

    public string RoleId { get; set; } = "";
}
