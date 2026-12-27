namespace Slotter.Wiki;

/// <summary>Who may read a wiki page (besides holders of <see cref="Authorization.Permissions.ManageWiki"/>).</summary>
public enum WikiAudience
{
    /// <summary>Everyone, also visitors who are not signed in.</summary>
    Everyone,

    /// <summary>All signed-in users.</summary>
    SignedIn,

    /// <summary>Holders of one of <see cref="WikiPage.Roles"/>; nobody if none is left.</summary>
    Roles,
}

/// <summary>A wiki page, e.g. operating instructions of a machine. Its title and content are kept in <see cref="WikiPageVersion"/>s.</summary>
public class WikiPage
{
    public const int TitleMaxLength = 200;
    public const int AddressMaxLength = 100;
    public const int ContentMaxLength = 200_000;

    public int Id { get; set; }

    public string Title { get; set; } = "";

    /// <summary><see cref="Title"/> in upper case, for uniqueness ignoring case.</summary>
    public string NormalizedTitle { get; set; } = "";

    /// <summary>Part of the page's URL (<c>/wiki/{address}</c>); fixed after creation.</summary>
    public string Address { get; set; } = "";

    /// <summary>Sanitized HTML (see <see cref="WikiHtml"/>).</summary>
    public string Content { get; set; } = "";

    /// <summary>Text of <see cref="Content"/> without markup, for the search.</summary>
    public string PlainText { get; set; } = "";

    public int? ParentId { get; set; }

    public WikiAudience Audience { get; set; } = WikiAudience.SignedIn;

    /// <summary>Incremented on every save or restore; a save based on an older value is rejected.</summary>
    public int Revision { get; set; }

    /// <summary>UTC time of the last change of title or content.</summary>
    public DateTime UpdatedAt { get; set; }

    public List<WikiPageRole> Roles { get; set; } = [];

    public List<WikiPageResource> Resources { get; set; } = [];
}

public class WikiPageRole
{
    public int PageId { get; set; }

    public string RoleId { get; set; } = "";
}

public class WikiPageResource
{
    public int PageId { get; set; }

    public int ResourceId { get; set; }
}

/// <summary>Title and content of a page as saved at one time.</summary>
public class WikiPageVersion
{
    public int Id { get; set; }

    public int PageId { get; set; }

    /// <summary>1 for the first version of a page, counting up.</summary>
    public int Number { get; set; }

    public string Title { get; set; } = "";

    public string Content { get; set; } = "";

    /// <summary>Null once the account is deleted ("deleted user").</summary>
    public string? AuthorId { get; set; }

    /// <summary>UTC time of the save.</summary>
    public DateTime CreatedAt { get; set; }
}
