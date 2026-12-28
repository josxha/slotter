namespace Slotter.Projects;

/// <summary>Who may read a project page besides its members and holders of <see cref="Authorization.Permissions.ModerateProjects"/>.</summary>
public enum ProjectVisibility
{
    /// <summary>All signed-in users.</summary>
    SignedIn,

    /// <summary>Also visitors who are not signed in.</summary>
    Public,
}

/// <summary>A project page documented by its members, e.g. a laser-cut box. Title, content and items are kept in <see cref="ProjectVersion"/>s.</summary>
public class Project
{
    public const int TitleMaxLength = 200;
    public const int ContentMaxLength = 200_000;

    public int Id { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Sanitized HTML (see <see cref="Wiki.WikiHtml"/>).</summary>
    public string Content { get; set; } = "";

    /// <summary>Text of <see cref="Content"/> without markup, for the search.</summary>
    public string PlainText { get; set; } = "";

    public ProjectVisibility Visibility { get; set; } = ProjectVisibility.SignedIn;

    /// <summary>The project this one is a rebuild of; null when it is none or the original was deleted.</summary>
    public int? OriginalId { get; set; }

    /// <summary>Incremented on every save or restore; a save based on an older value is rejected.</summary>
    public int Revision { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC time of the last change of title, content or items.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Bill of materials, ordered by <see cref="ProjectItem.Position"/>.</summary>
    public List<ProjectItem> Items { get; set; } = [];

    public List<ProjectMember> Members { get; set; } = [];
}

/// <summary>An item of the bill of materials.</summary>
public class ProjectItem
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 1_000;
    public const int UrlMaxLength = 2_000;
    public const int MaxCount = 100_000;

    public int Id { get; set; }

    public int ProjectId { get; set; }

    /// <summary>0-based order as entered.</summary>
    public int Position { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    public int Count { get; set; } = 1;

    /// <summary>Absolute <c>http</c> or <c>https</c> URL.</summary>
    public string? Url { get; set; }
}

public class ProjectMember
{
    public int ProjectId { get; set; }

    public string UserId { get; set; } = "";

    /// <summary>UTC.</summary>
    public DateTime AddedAt { get; set; }
}

/// <summary>An item as kept in a version.</summary>
public sealed record ProjectItemSnapshot(string Name, string? Description, int Count, string? Url);

/// <summary>Title, content and items of a project as saved at one time.</summary>
public class ProjectVersion
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    /// <summary>1 for the first version of a project, counting up.</summary>
    public int Number { get; set; }

    public string Title { get; set; } = "";

    public string Content { get; set; } = "";

    public List<ProjectItemSnapshot> Items { get; set; } = [];

    /// <summary>Null once the account is deleted or the project lost its last member ("anonymous").</summary>
    public string? AuthorId { get; set; }

    /// <summary>UTC time of the save.</summary>
    public DateTime CreatedAt { get; set; }
}
