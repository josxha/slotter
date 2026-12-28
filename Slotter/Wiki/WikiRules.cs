using System.Globalization;
using System.Text;

namespace Slotter.Wiki;

public static class WikiFields
{
    public const string Title = "Title";
    public const string Address = "Address";
    public const string Content = "Content";
    public const string Parent = "Parent";
    public const string Roles = "Roles";
    public const string General = "General";
}

/// <summary>Validation problem; UI text from resx <c>Wiki_Issue_{Code}</c>.</summary>
public enum WikiIssueCode
{
    TitleRequired,
    TitleTooLong,
    TitleTaken,
    AddressInvalid,
    AddressTaken,
    ContentTooLong,
    ParentCycle,
    ParentNotFound,
    RolesRequired,
    ChangedMeanwhile,
    HasChildren,
    NotFound,
    NotAllowed,
}

/// <param name="Count">Number for messages that need one (child pages).</param>
public sealed record WikiIssue(WikiIssueCode Code, string Field, int Count = 0);

/// <summary>Audience and parent of a page, enough to decide who may read it.</summary>
public sealed record WikiPageAccess(int Id, int? ParentId, WikiAudience Audience, IReadOnlyCollection<string> RoleIds, int? ResourceId = null);

/// <summary>Addresses, validation and readability of wiki pages; free of EF Core and UI so it can be unit-tested.</summary>
public static class WikiRules
{
    /// <summary>Characters of the text the start page shows per section.</summary>
    public const int PreviewLength = 200;

    /// <summary>The beginning of <paramref name="plainText"/>: whitespace collapsed, cut after a whole word with "…" when longer.</summary>
    public static string Preview(string plainText)
    {
        var text = string.Join(' ', plainText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length <= PreviewLength)
        {
            return text;
        }

        var cut = text.LastIndexOf(' ', PreviewLength);
        return string.Concat(text.AsSpan(0, cut > 0 ? cut : PreviewLength), "…");
    }

    /// <summary>Path below <c>/wiki/</c> of the overview page of a resource; <c>resources</c> is a reserved address.</summary>
    public static string ResourceAddress(int resourceId) => string.Create(CultureInfo.InvariantCulture, $"resources/{resourceId}");

    /// <summary>Addresses that are paths of the wiki's own pages.</summary>
    public static readonly IReadOnlySet<string> ReservedAddresses = new HashSet<string>(StringComparer.Ordinal) { "new", "index", "resources" };

    /// <summary>Lowercase letters, digits and single hyphens, starting and ending with a letter or digit, not reserved.</summary>
    public static bool IsValidAddress(string address)
    {
        if (address.Length is 0 or > WikiPage.AddressMaxLength || ReservedAddresses.Contains(address))
        {
            return false;
        }

        for (var i = 0; i < address.Length; i++)
        {
            var c = address[i];
            var alnum = c is >= 'a' and <= 'z' or >= '0' and <= '9';
            if (!alnum && (c != '-' || i == 0 || i == address.Length - 1 || address[i - 1] == '-'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Address derived from a title: umlauts transliterated, accents removed, other characters as single hyphens.</summary>
    public static string AddressFrom(string title)
    {
        var lower = title.Trim().ToLowerInvariant()
            .Replace("ä", "ae", StringComparison.Ordinal).Replace("ö", "oe", StringComparison.Ordinal)
            .Replace("ü", "ue", StringComparison.Ordinal).Replace("ß", "ss", StringComparison.Ordinal);
        var result = new StringBuilder();
        foreach (var c in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                result.Append(c);
            }
            else if (result.Length > 0 && result[^1] != '-')
            {
                result.Append('-');
            }
        }

        var address = result.ToString();
        if (address.Length > WikiPage.AddressMaxLength)
        {
            address = address[..WikiPage.AddressMaxLength];
        }

        address = address.Trim('-');
        return address.Length == 0 ? "page" : ReservedAddresses.Contains(address) ? $"{address}-page" : address;
    }

    /// <summary>
    /// <paramref name="address"/> if it is free, else with the first free suffix <c>-2</c>, <c>-3</c>, … (cut to the maximum length).
    /// </summary>
    public static string FreeAddress(string address, Func<string, bool> taken)
    {
        if (!taken(address))
        {
            return address;
        }

        for (var n = 2; ; n++)
        {
            var suffix = "-" + n.ToString(CultureInfo.InvariantCulture);
            var candidate = (address.Length + suffix.Length > WikiPage.AddressMaxLength
                ? address[..(WikiPage.AddressMaxLength - suffix.Length)].TrimEnd('-')
                : address) + suffix;
            if (!taken(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>Trims the title, drops roles unless the audience is roles, and returns the problems of title, content and roles.</summary>
    public static List<WikiIssue> NormalizeAndValidate(WikiPage page)
    {
        page.Title = page.Title.Trim();
        page.NormalizedTitle = page.Title.ToUpperInvariant();
        if (page.Audience != WikiAudience.Roles)
        {
            page.Roles.Clear();
        }

        page.Roles = page.Roles.DistinctBy(r => r.RoleId).ToList();
        if (page.ParentId is not null)
        {
            // A page under another page belongs to the resource of its branch.
            page.ResourceId = null;
        }

        var issues = new List<WikiIssue>();
        if (page.Title.Length == 0)
        {
            issues.Add(new(WikiIssueCode.TitleRequired, WikiFields.Title));
        }
        else if (page.Title.Length > WikiPage.TitleMaxLength)
        {
            issues.Add(new(WikiIssueCode.TitleTooLong, WikiFields.Title));
        }

        if (page.Content.Length > WikiPage.ContentMaxLength)
        {
            issues.Add(new(WikiIssueCode.ContentTooLong, WikiFields.Content));
        }

        if (page.Audience == WikiAudience.Roles && page.Roles.Count == 0)
        {
            issues.Add(new(WikiIssueCode.RolesRequired, WikiFields.Roles));
        }

        return issues;
    }

    /// <summary>Whether making <paramref name="parentId"/> the parent of <paramref name="pageId"/> would make the page its own ancestor.</summary>
    public static bool CreatesCycle(int pageId, int? parentId, IReadOnlyDictionary<int, int?> parents)
    {
        var seen = new HashSet<int>();
        for (var current = parentId; current is { } id; current = parents.GetValueOrDefault(id))
        {
            if (id == pageId || !seen.Add(id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a page's own audience includes a viewer; <paramref name="roleIds"/> is null for visitors who are not signed in.</summary>
    public static bool AudienceIncludes(WikiPageAccess page, IReadOnlySet<string>? roleIds) => page.Audience switch
    {
        WikiAudience.Public => true,
        WikiAudience.SignedIn => roleIds is not null,
        _ => roleIds is not null && page.RoleIds.Any(roleIds.Contains),
    };

    /// <summary>
    /// Ids of the pages a viewer may read: its audience includes the viewer and its parent, if any, is readable.
    /// <paramref name="manager"/> (holds "Manage wiki") reads all pages.
    /// </summary>
    public static IReadOnlySet<int> Readable(IReadOnlyCollection<WikiPageAccess> pages, IReadOnlySet<string>? roleIds, bool manager)
    {
        if (manager)
        {
            return pages.Select(p => p.Id).ToHashSet();
        }

        var byId = pages.ToDictionary(p => p.Id);
        var memo = new Dictionary<int, bool>();
        bool IsReadable(int id, int depth)
        {
            if (memo.TryGetValue(id, out var known))
            {
                return known;
            }

            // Depth guards against a stored cycle; the service never stores one.
            // A page of a resource sits below the resource's overview page, which only signed-in users read.
            var readable = depth <= pages.Count && byId.TryGetValue(id, out var page) && AudienceIncludes(page, roleIds)
                           && (page.ParentId is { } parent ? IsReadable(parent, depth + 1) : page.ResourceId is null || roleIds is not null);
            memo[id] = readable;
            return readable;
        }

        return pages.Where(p => IsReadable(p.Id, 0)).Select(p => p.Id).ToHashSet();
    }
}
