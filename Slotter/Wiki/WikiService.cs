using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Localization;

namespace Slotter.Wiki;

public sealed record WikiResult(IReadOnlyList<WikiIssue> Errors, string? Address = null)
{
    public bool Succeeded => Errors.Count == 0;

    public static WikiResult Fail(WikiIssueCode code, string field = WikiFields.General, int count = 0) => new([new(code, field, count)]);
}

/// <summary>A page as listed in the tree, search results and links.</summary>
public sealed record WikiPageLink(int Id, string Title, string Address);

/// <summary>A page of the tree with its readable child pages, sorted by title.</summary>
public sealed record WikiTreeNode(WikiPageLink Page, IReadOnlyList<WikiTreeNode> Children);

/// <summary>A top-level page as the start page shows it.</summary>
/// <param name="Preview">The beginning of its text.</param>
/// <param name="Children">Its readable child pages, sorted by title.</param>
public sealed record WikiSection(WikiPageLink Page, string Preview, IReadOnlyList<WikiPageLink> Children);

/// <summary>A page as the page view shows it.</summary>
/// <param name="Parents">From the top-level page (or the overview page of its resource) down to the direct parent.</param>
/// <param name="Tree">For the page menu: the tree of its resource if the page belongs to one, else the pages that belong to no resource.</param>
/// <param name="Resources">For the page menu: links to the overview pages; empty in a resource's tree and for visitors.</param>
/// <param name="UpdatedAt">UTC time of the last change of title or content.</param>
public sealed record WikiPageView(
    WikiPage Page, IReadOnlyList<WikiPageLink> Parents, IReadOnlyList<WikiTreeNode> Tree, IReadOnlyList<WikiPageLink> Resources, DateTime UpdatedAt);

/// <summary>A resource as its overview page shows it: name and description in the content language, settings that apply, in minutes.</summary>
/// <param name="AccessRoles">Names of the roles with booking access unless <paramref name="BookableByAll"/>.</param>
public sealed record WikiResourceInfo(
    int Id, string Name, string? Description, string? Group, decimal Price, Bookables.PriceUnit PriceUnit, int SlotMinutes, int MinDurationMinutes,
    int? BookingHorizonMinutes, int? CancellationDeadlineMinutes, int BufferBeforeMinutes, int BufferAfterMinutes, bool BookableByAll,
    IReadOnlyList<string> AccessRoles);

/// <summary>The overview page of a resource.</summary>
/// <param name="Tree">The resource's overview node with its readable pages below, for the page menu.</param>
public sealed record WikiResourceView(WikiResourceInfo Resource, IReadOnlyList<WikiTreeNode> Tree);

public enum WikiPageState
{
    Found,

    /// <summary>Unknown address, or a page the signed-in viewer may not read.</summary>
    NotFound,

    /// <summary>A page a visitor who is not signed in may not read; the visitor should sign in.</summary>
    SignInRequired,
}

/// <param name="AuthorName">Null once the account is deleted.</param>
public sealed record WikiVersionInfo(int Number, string Title, string Content, string? AuthorName, DateTime CreatedAt);

/// <summary>A role or resource to choose in the page form.</summary>
public sealed record WikiChoice(string Id, string Name);

/// <summary>
/// Reads and manages wiki pages. Reading follows each page's audience and its parent (see <see cref="WikiRules.Readable"/>); changes require
/// <see cref="Permissions.ManageWiki"/> and are recorded in the event log.
/// </summary>
public sealed class WikiService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events)
{
    /// <summary>Whether the viewer may manage pages.</summary>
    public async Task<bool> MayManageAsync(ClaimsPrincipal viewer, CancellationToken ct = default) =>
        viewer.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId && await permissions.HasPermissionAsync(userId, Permissions.ManageWiki, ct);

    /// <summary>Whether the navigation entry is shown: the viewer may read a page or manage the wiki.</summary>
    public async Task<bool> ShowsEntryAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (readable, manager) = await ReadableAsync(db, viewer, ct);
        return manager || readable.Count > 0;
    }

    /// <summary>Readable pages that belong to no resource as a tree: top-level pages, each with its child pages, sorted by title.</summary>
    public async Task<IReadOnlyList<WikiTreeNode>> GetTreeAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (readable, _) = await ReadableAsync(db, viewer, ct);
        return Branch(await RowsAsync(db, ct), readable, r => r.ResourceId is null);
    }

    /// <summary>
    /// For signed-in viewers, every resource by name as overview node (<see cref="WikiRules.ResourceAddress"/>, id 0) with its readable pages
    /// below; empty for visitors.
    /// </summary>
    public async Task<IReadOnlyList<WikiTreeNode>> GetResourceTreesAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (readable, _) = await ReadableAsync(db, viewer, ct);
        return await ResourceTreesAsync(db, viewer, readable, null, ct);
    }

    /// <summary>Readable top-level pages (of no resource) with the beginning of their text and their readable child pages, sorted by title.</summary>
    public async Task<IReadOnlyList<WikiSection>> GetSectionsAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (readable, _) = await ReadableAsync(db, viewer, ct);
        var tree = Branch(await RowsAsync(db, ct), readable, r => r.ResourceId is null);
        var ids = tree.Select(n => n.Page.Id).ToList();
        var texts = await db.WikiPages.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.PlainText, ct);
        return tree.Select(n => new WikiSection(n.Page, WikiRules.Preview(texts[n.Page.Id]), n.Children.Select(c => c.Page).ToList())).ToList();
    }

    /// <summary>The overview page of the resource <paramref name="resourceId"/>; visitors who are not signed in must sign in first.</summary>
    public async Task<(WikiPageState State, WikiResourceView? View)> GetResourceViewAsync(ClaimsPrincipal viewer, int resourceId,
        CancellationToken ct = default)
    {
        if (!IsSignedIn(viewer))
        {
            return (WikiPageState.SignInRequired, null);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resource = await db.Resources.AsNoTracking()
            .Include(r => r.OwnAccessRoles)
            .Include(r => r.Group!).ThenInclude(g => g.AccessRoles)
            .FirstOrDefaultAsync(r => r.Id == resourceId, ct);
        if (resource is null)
        {
            return (WikiPageState.NotFound, null);
        }

        var roleIds = resource.BookableByAll ? [] : resource.AccessRoleIds.ToList();
        var roleNames = await db.Roles.AsNoTracking().Where(r => roleIds.Contains(r.Id)).Select(r => r.Name ?? r.Id).ToListAsync(ct);
        var info = new WikiResourceInfo(
            resource.Id, resource.LocalName(), resource.LocalDescription(), resource.Group?.LocalName(), resource.Price, resource.PriceUnit,
            resource.SlotMinutes, resource.EffectiveMinDurationMinutes, resource.BookingHorizonMinutes, resource.CancellationDeadlineMinutes,
            resource.BufferBeforeMinutes, resource.BufferAfterMinutes, resource.BookableByAll,
            roleNames.Order(StringComparer.CurrentCultureIgnoreCase).ToList());
        var (readable, _) = await ReadableAsync(db, viewer, ct);
        return (WikiPageState.Found, new WikiResourceView(info, await ResourceTreesAsync(db, viewer, readable, resourceId, ct)));
    }

    private sealed record PageRow(int Id, string Title, string Address, int? ParentId, int? ResourceId);

    private static Task<List<PageRow>> RowsAsync(ApplicationDbContext db, CancellationToken ct) =>
        db.WikiPages.AsNoTracking().Select(p => new PageRow(p.Id, p.Title, p.Address, p.ParentId, p.ResourceId)).ToListAsync(ct);

    /// <summary>Readable pages below the top-level pages that match <paramref name="isTop"/>, sorted by title.</summary>
    private static IReadOnlyList<WikiTreeNode> Branch(List<PageRow> rows, IReadOnlySet<int> readable, Func<PageRow, bool> isTop)
    {
        var children = rows.Where(r => readable.Contains(r.Id)).ToLookup(r => r.ParentId);
        IReadOnlyList<WikiTreeNode> Build(IEnumerable<PageRow> level) => level
            .OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new WikiTreeNode(new WikiPageLink(p.Id, p.Title, p.Address), Build(children[p.Id])))
            .ToList();
        return Build(children[null].Where(isTop));
    }

    /// <summary>Overview nodes of all resources, or of <paramref name="only"/>, with their readable pages; empty for visitors.</summary>
    private static async Task<IReadOnlyList<WikiTreeNode>> ResourceTreesAsync(ApplicationDbContext db, ClaimsPrincipal viewer,
        IReadOnlySet<int> readable, int? only, CancellationToken ct)
    {
        if (!IsSignedIn(viewer))
        {
            return [];
        }

        var resources = await db.Resources.AsNoTracking().Where(r => only == null || r.Id == only).ToListAsync(ct);
        var rows = await RowsAsync(db, ct);
        return resources
            .Select(r => (r.Id, Name: r.LocalName()))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(r => new WikiTreeNode(new WikiPageLink(0, r.Name, WikiRules.ResourceAddress(r.Id)), Branch(rows, readable, p => p.ResourceId == r.Id)))
            .ToList();
    }

    /// <summary>Readable pages whose title or text contains <paramref name="term"/> ignoring case; title hits first, then by title.</summary>
    public async Task<IReadOnlyList<WikiPageLink>> SearchAsync(ClaimsPrincipal viewer, string term, CancellationToken ct = default)
    {
        term = term.Trim();
        if (term.Length == 0)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (readable, _) = await ReadableAsync(db, viewer, ct);
        var pattern = "%" + EscapeLike(term) + "%";
        var hits = await db.WikiPages.AsNoTracking()
            .Where(p => readable.Contains(p.Id) && (EF.Functions.ILike(p.Title, pattern, "\\") || EF.Functions.ILike(p.PlainText, pattern, "\\")))
            .Select(p => new { p.Id, p.Title, p.Address })
            .ToListAsync(ct);
        return hits
            .OrderBy(p => p.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
            .ThenBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new WikiPageLink(p.Id, p.Title, p.Address))
            .ToList();
    }

    /// <summary>The page at <paramref name="address"/> if the viewer may read it.</summary>
    public async Task<(WikiPageState State, WikiPageView? View)> GetViewAsync(ClaimsPrincipal viewer, string address, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var page = await db.WikiPages.AsNoTracking().FirstOrDefaultAsync(p => p.Address == address, ct);
        if (page is null)
        {
            return (WikiPageState.NotFound, null);
        }

        var (readable, _) = await ReadableAsync(db, viewer, ct);
        if (!readable.Contains(page.Id))
        {
            return (IsSignedIn(viewer) ? WikiPageState.NotFound : WikiPageState.SignInRequired, null);
        }

        var all = await RowsAsync(db, ct);
        var byId = all.ToDictionary(p => p.Id);
        var parents = new List<WikiPageLink>();
        var top = byId[page.Id];
        for (var id = page.ParentId; id is { } current && byId.TryGetValue(current, out var parent) && parents.Count < all.Count; id = parent.ParentId)
        {
            parents.Insert(0, new WikiPageLink(parent.Id, parent.Title, parent.Address));
            top = parent;
        }

        if (top.ResourceId is { } resourceId)
        {
            var resourceTree = await ResourceTreesAsync(db, viewer, readable, resourceId, ct);
            parents.InsertRange(0, resourceTree.Select(n => n.Page));
            return (WikiPageState.Found, new WikiPageView(page, parents, resourceTree, [], page.UpdatedAt));
        }

        var resources = (await ResourceTreesAsync(db, viewer, readable, null, ct)).Select(n => n.Page).ToList();
        return (WikiPageState.Found, new WikiPageView(page, parents, Branch(all, readable, r => r.ResourceId is null), resources, page.UpdatedAt));
    }

    /// <summary>A page with its roles for the edit form; null if the address is unknown.</summary>
    public async Task<WikiPage?> GetForEditAsync(string address, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.WikiPages.AsNoTracking().Include(p => p.Roles).FirstOrDefaultAsync(p => p.Address == address, ct);
    }

    /// <summary>Pages that may be the parent of <paramref name="pageId"/> (0 for a new page): all but the page and its descendants, by title.</summary>
    public async Task<IReadOnlyList<WikiPageLink>> GetParentChoicesAsync(int pageId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var pages = await db.WikiPages.AsNoTracking().Select(p => new { p.Id, p.Title, p.Address, p.ParentId }).ToListAsync(ct);
        var parents = pages.ToDictionary(p => p.Id, p => p.ParentId);
        return pages.Where(p => pageId == 0 || !WikiRules.CreatesCycle(pageId, p.Id, parents))
            .OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new WikiPageLink(p.Id, p.Title, p.Address)).ToList();
    }

    /// <summary>Roles to choose as audience, by name; roles holding all permissions are left out.</summary>
    public async Task<IReadOnlyList<WikiChoice>> GetRoleChoicesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking().Select(r => new WikiChoice(r.Id, r.Name ?? r.Id)).ToListAsync(ct);
        // "All signed-in users" is an audience of its own.
        return roles.Where(r => !BuiltInRoles.HoldsAllPermissions(r.Id) && r.Id != BuiltInRoles.SignedInUsersId).OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Resources a page can be placed under, by name in the UI language.</summary>
    public async Task<IReadOnlyList<WikiChoice>> GetResourceChoicesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resources = await db.Resources.AsNoTracking().ToListAsync(ct);
        return resources.Select(r => new WikiChoice(r.Id.ToString(CultureInfo.InvariantCulture), r.LocalName()))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// Creates (<see cref="WikiPage.Id"/> = 0) or updates a page. <see cref="WikiPage.Revision"/> of <paramref name="input"/> is the revision
    /// the user opened; a newer stored revision rejects the save. A new page without address gets one from its title.
    /// </summary>
    public async Task<WikiResult> SaveAsync(ClaimsPrincipal actor, WikiPage input, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return WikiResult.Fail(WikiIssueCode.NotAllowed);
        }

        // A copy: the form keeps what the user entered if the save is rejected.
        input = Copy(input);
        input.Content = WikiHtml.Sanitize(input.Content);
        var issues = WikiRules.NormalizeAndValidate(input);
        var isNew = input.Id == 0;
        input.Address = input.Address.Trim();
        // A new page without address gets one from the title; an existing page keeps an address.
        if ((input.Address.Length > 0 || !isNew) && !WikiRules.IsValidAddress(input.Address))
        {
            issues.Add(new(WikiIssueCode.AddressInvalid, WikiFields.Address));
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        WikiPage? entity = null;
        if (!isNew)
        {
            entity = await db.WikiPages.Include(p => p.Roles).FirstOrDefaultAsync(p => p.Id == input.Id, ct);
            if (entity is null)
            {
                return WikiResult.Fail(WikiIssueCode.NotFound);
            }

            if (entity.Revision != input.Revision)
            {
                return WikiResult.Fail(WikiIssueCode.ChangedMeanwhile);
            }
        }

        if (input.Title.Length > 0 && await db.WikiPages.AnyAsync(p => p.NormalizedTitle == input.NormalizedTitle && p.Id != input.Id, ct))
        {
            issues.Add(new(WikiIssueCode.TitleTaken, WikiFields.Title));
        }

        if (input.ParentId is { } parentId)
        {
            var parents = await db.WikiPages.Select(p => new { p.Id, p.ParentId }).ToDictionaryAsync(p => p.Id, p => p.ParentId, ct);
            if (!parents.ContainsKey(parentId))
            {
                issues.Add(new(WikiIssueCode.ParentNotFound, WikiFields.Parent));
            }
            else if (!isNew && WikiRules.CreatesCycle(input.Id, parentId, parents))
            {
                issues.Add(new(WikiIssueCode.ParentCycle, WikiFields.Parent));
            }
        }

        if (input.ResourceId is { } resourceId && !await db.Resources.AnyAsync(r => r.Id == resourceId, ct))
        {
            issues.Add(new(WikiIssueCode.ParentNotFound, WikiFields.Parent));
        }

        var roleIds = input.Roles.Select(r => r.RoleId).ToList();
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
        {
            // A chosen role was deleted meanwhile.
            issues.Add(new(WikiIssueCode.RolesRequired, WikiFields.Roles));
        }

        if (input.Address.Length > 0 && await db.WikiPages.AnyAsync(p => p.Address == input.Address && p.Id != input.Id, ct))
        {
            issues.Add(new(WikiIssueCode.AddressTaken, WikiFields.Address));
        }

        if (issues.Count > 0)
        {
            return new WikiResult(issues);
        }

        if (entity is null)
        {
            var addresses = await db.WikiPages.Select(p => p.Address).ToListAsync(ct);
            var taken = addresses.ToHashSet(StringComparer.Ordinal);
            entity = new WikiPage
            {
                Address = input.Address.Length > 0 ? input.Address : WikiRules.FreeAddress(WikiRules.AddressFrom(input.Title), taken.Contains),
            };
            db.WikiPages.Add(entity);
        }

        var contentChanged = isNew || entity.Title != input.Title || entity.Content != input.Content;
        if (!isNew)
        {
            entity.Address = input.Address;
        }

        entity.Title = input.Title;
        entity.NormalizedTitle = input.NormalizedTitle;
        entity.Content = input.Content;
        entity.PlainText = WikiHtml.ToPlainText(input.Content);
        entity.ParentId = input.ParentId;
        entity.ResourceId = input.ResourceId;
        entity.Audience = input.Audience;
        entity.Revision++;
        entity.Roles.RemoveAll(r => !roleIds.Contains(r.RoleId));
        entity.Roles.AddRange(roleIds.Where(id => entity.Roles.All(r => r.RoleId != id)).Select(id => new WikiPageRole { RoleId = id }));
        if (contentChanged)
        {
            entity.UpdatedAt = clock.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        if (contentChanged)
        {
            await AddVersionAsync(db, entity, actor, ct);
        }

        await tx.CommitAsync(ct);
        await RecordAsync(actor, isNew ? EventTypes.Wiki.Created : EventTypes.Wiki.Changed, entity);
        return new WikiResult([], entity.Address);
    }

    private static WikiPage Copy(WikiPage page) => new()
    {
        Id = page.Id, Title = page.Title, Address = page.Address, Content = page.Content, ParentId = page.ParentId, ResourceId = page.ResourceId,
        Audience = page.Audience, Revision = page.Revision, Roles = page.Roles.Select(r => new WikiPageRole { RoleId = r.RoleId }).ToList(),
    };

    /// <summary>Versions of a page, newest first; null if the address is unknown.</summary>
    public async Task<IReadOnlyList<WikiVersionInfo>?> GetVersionsAsync(string address, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.WikiPages.AsNoTracking().FirstOrDefaultAsync(p => p.Address == address, ct) is not { } page)
        {
            return null;
        }

        var versions = await (from v in db.WikiPageVersions.AsNoTracking()
                              where v.PageId == page.Id
                              join u in db.Users on v.AuthorId equals u.Id into authors
                              from u in authors.DefaultIfEmpty()
                              orderby v.Number descending
                              select new { v.Number, v.Title, v.Content, v.CreatedAt, u.UserName, u.FirstName, u.LastName, HasAuthor = u != null })
            .ToListAsync(ct);
        return versions.Select(v => new WikiVersionInfo(v.Number, v.Title, v.Content,
            v.HasAuthor ? AuthorName(v.UserName, v.FirstName, v.LastName) : null, v.CreatedAt)).ToList();
    }

    /// <summary>Sets title and content of the page to those of version <paramref name="number"/>, kept as a new version by <paramref name="actor"/>.</summary>
    public async Task<WikiResult> RestoreAsync(ClaimsPrincipal actor, string address, int number, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return WikiResult.Fail(WikiIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.WikiPages.FirstOrDefaultAsync(p => p.Address == address, ct) is not { } page
            || await db.WikiPageVersions.AsNoTracking().FirstOrDefaultAsync(v => v.PageId == page.Id && v.Number == number, ct) is not { } version)
        {
            return WikiResult.Fail(WikiIssueCode.NotFound);
        }

        var normalized = version.Title.ToUpperInvariant();
        if (await db.WikiPages.AnyAsync(p => p.NormalizedTitle == normalized && p.Id != page.Id, ct))
        {
            return WikiResult.Fail(WikiIssueCode.TitleTaken, WikiFields.Title);
        }

        page.Title = version.Title;
        page.NormalizedTitle = normalized;
        page.Content = WikiHtml.Sanitize(version.Content);
        page.PlainText = WikiHtml.ToPlainText(page.Content);
        page.Revision++;
        page.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await AddVersionAsync(db, page, actor, ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Wiki.Restored, page);
        return new WikiResult([], page.Address);
    }

    /// <summary>Deletes a page with its versions and resource links; rejected while it has child pages.</summary>
    public async Task<WikiResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return WikiResult.Fail(WikiIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.WikiPages.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } page)
        {
            return WikiResult.Fail(WikiIssueCode.NotFound);
        }

        var children = await db.WikiPages.CountAsync(p => p.ParentId == id, ct);
        if (children > 0)
        {
            return WikiResult.Fail(WikiIssueCode.HasChildren, count: children);
        }

        db.WikiPages.Remove(page);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Wiki.Deleted, page);
        return new WikiResult([]);
    }

    /// <summary>Ids of the pages the viewer may read, and whether the viewer manages the wiki.</summary>
    internal async Task<(IReadOnlySet<int> Readable, bool Manager)> ReadableAsync(ApplicationDbContext db, ClaimsPrincipal viewer, CancellationToken ct)
    {
        IReadOnlySet<string>? roleIds = null;
        var manager = false;
        if (viewer.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
        {
            // The view's roles in a view as roles, like the permission check below.
            roleIds = await permissions.RoleIdsOfAsync(userId, ct);
            manager = await permissions.HasPermissionAsync(userId, Permissions.ManageWiki, ct);
        }

        var pages = await db.WikiPages.AsNoTracking()
            .Select(p => new WikiPageAccess(p.Id, p.ParentId, p.Audience, p.Roles.Select(r => r.RoleId).ToList(), p.ResourceId))
            .ToListAsync(ct);
        return (WikiRules.Readable(pages, roleIds, manager), manager);
    }

    /// <summary>Name shown for an author: first and last name, else the user name.</summary>
    public static string AuthorName(string? userName, string? firstName, string? lastName)
    {
        var full = $"{firstName} {lastName}".Trim();
        return full.Length > 0 ? full : userName ?? "";
    }

    private async Task AddVersionAsync(ApplicationDbContext db, WikiPage page, ClaimsPrincipal actor, CancellationToken ct)
    {
        var last = await db.WikiPageVersions.Where(v => v.PageId == page.Id).MaxAsync(v => (int?)v.Number, ct) ?? 0;
        db.WikiPageVersions.Add(new WikiPageVersion
        {
            PageId = page.Id,
            Number = last + 1,
            Title = page.Title,
            Content = page.Content,
            AuthorId = actor.FindFirstValue(ClaimTypes.NameIdentifier),
            CreatedAt = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    private static bool IsSignedIn(ClaimsPrincipal viewer) => viewer.FindFirstValue(ClaimTypes.NameIdentifier) is not null;

    private static string EscapeLike(string term) =>
        term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    private Task RecordAsync(ClaimsPrincipal actor, string type, WikiPage page) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Wiki, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.WikiPage, page.Id.ToString(CultureInfo.InvariantCulture), page.Title)));
}
