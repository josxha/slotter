namespace Slotter.Projects;

public static class ProjectFields
{
    public const string Title = "Title";
    public const string Content = "Content";
    public const string Items = "Items";
    public const string Members = "Members";
    public const string General = "General";

    /// <summary>Field of item <paramref name="index"/> (0-based), e.g. <c>Items[2].Url</c>.</summary>
    public static string Item(int index, string field) => $"{Items}[{index}].{field}";

    public const string ItemName = "Name";
    public const string ItemDescription = "Description";
    public const string ItemCount = "Count";
    public const string ItemUrl = "Url";
}

/// <summary>Validation problem; UI text from resx <c>Project_Issue_{Code}</c>.</summary>
public enum ProjectIssueCode
{
    TitleRequired,
    TitleTooLong,
    ContentTooLong,
    ItemNameRequired,
    ItemNameTooLong,
    ItemDescriptionTooLong,
    ItemCountInvalid,
    ItemUrlInvalid,
    ChangedMeanwhile,
    AlreadyMember,
    NotMember,
    UserNotFound,
    NotFound,
    NotAllowed,
}

public sealed record ProjectIssue(ProjectIssueCode Code, string Field);

/// <summary>Validation, reading and changing rights of project pages; free of EF Core and UI so it can be unit-tested.</summary>
public static class ProjectRules
{
    /// <summary>
    /// Whether a viewer may read a project with <paramref name="visibility"/>. Members and moderators are signed in, so they read every
    /// project.
    /// </summary>
    public static bool CanRead(ProjectVisibility visibility, bool signedIn) => visibility == ProjectVisibility.Public || signedIn;

    /// <summary>
    /// Whether <paramref name="userId"/> may change the project: members and moderators. A project without members can only be changed by
    /// moderators.
    /// </summary>
    public static bool CanChange(IReadOnlyCollection<string> memberIds, string? userId, bool moderator) =>
        moderator || (userId is not null && memberIds.Contains(userId));

    /// <summary>Trims title and items, numbers the items, and returns the problems of the title, content and items.</summary>
    public static List<ProjectIssue> NormalizeAndValidate(Project project)
    {
        var issues = new List<ProjectIssue>();
        project.Title = project.Title.Trim();
        if (project.Title.Length == 0)
        {
            issues.Add(new(ProjectIssueCode.TitleRequired, ProjectFields.Title));
        }
        else if (project.Title.Length > Project.TitleMaxLength)
        {
            issues.Add(new(ProjectIssueCode.TitleTooLong, ProjectFields.Title));
        }

        if (project.Content.Length > Project.ContentMaxLength)
        {
            issues.Add(new(ProjectIssueCode.ContentTooLong, ProjectFields.Content));
        }

        for (var i = 0; i < project.Items.Count; i++)
        {
            var item = project.Items[i];
            item.Position = i;
            item.Name = item.Name.Trim();
            item.Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();
            item.Url = string.IsNullOrWhiteSpace(item.Url) ? null : item.Url.Trim();
            if (item.Name.Length == 0)
            {
                issues.Add(new(ProjectIssueCode.ItemNameRequired, ProjectFields.Item(i, ProjectFields.ItemName)));
            }
            else if (item.Name.Length > ProjectItem.NameMaxLength)
            {
                issues.Add(new(ProjectIssueCode.ItemNameTooLong, ProjectFields.Item(i, ProjectFields.ItemName)));
            }

            if (item.Description?.Length > ProjectItem.DescriptionMaxLength)
            {
                issues.Add(new(ProjectIssueCode.ItemDescriptionTooLong, ProjectFields.Item(i, ProjectFields.ItemDescription)));
            }

            if (item.Count is < 1 or > ProjectItem.MaxCount)
            {
                issues.Add(new(ProjectIssueCode.ItemCountInvalid, ProjectFields.Item(i, ProjectFields.ItemCount)));
            }

            if (item.Url is not null && !IsValidUrl(item.Url))
            {
                issues.Add(new(ProjectIssueCode.ItemUrlInvalid, ProjectFields.Item(i, ProjectFields.ItemUrl)));
            }
        }

        return issues;
    }

    /// <summary>An absolute <c>http</c> or <c>https</c> URL of at most <see cref="ProjectItem.UrlMaxLength"/> characters.</summary>
    public static bool IsValidUrl(string url) =>
        url.Length <= ProjectItem.UrlMaxLength
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host)
        && !url.Any(char.IsWhiteSpace);

    /// <summary>Whether two item lists are equal in order and values.</summary>
    public static bool SameItems(IReadOnlyList<ProjectItemSnapshot> a, IReadOnlyList<ProjectItemSnapshot> b) => a.SequenceEqual(b);

    public static ProjectItemSnapshot Snapshot(ProjectItem item) => new(item.Name, item.Description, item.Count, item.Url);
}
