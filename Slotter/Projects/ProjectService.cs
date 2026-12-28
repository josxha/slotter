using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Wiki;

namespace Slotter.Projects;

public sealed record ProjectResult(IReadOnlyList<ProjectIssue> Errors, int Id = 0)
{
    public bool Succeeded => Errors.Count == 0;

    public static ProjectResult Fail(ProjectIssueCode code, string field = ProjectFields.General) => new([new(code, field)]);
}

/// <summary>A project as linked from other projects.</summary>
public sealed record ProjectLink(int Id, string Title);

/// <summary>A project in the list.</summary>
/// <param name="Original">The original if it is a rebuild the viewer may read.</param>
/// <param name="UpdatedAt">UTC time of the last change of title, content or items.</param>
public sealed record ProjectSummary(int Id, string Title, IReadOnlyList<BookingPerson> Members, ProjectLink? Original, DateTime UpdatedAt);

public enum ProjectState
{
    Found,

    /// <summary>Unknown id, or a project the signed-in viewer may not read.</summary>
    NotFound,

    /// <summary>A project a visitor who is not signed in may not read; the visitor should sign in.</summary>
    SignInRequired,
}

/// <summary>A project as the project page shows it.</summary>
/// <param name="Project">With items in order; not tracked.</param>
/// <param name="Original">The original if it is a rebuild the viewer may read.</param>
/// <param name="Rebuilds">Readable rebuilds, newest first.</param>
/// <param name="CanChange">Whether the viewer may edit, change members, restore and delete.</param>
/// <param name="CanRebuild">Whether the viewer may create a rebuild.</param>
/// <param name="IsMember">Whether the viewer is a member (may leave).</param>
public sealed record ProjectView(
    Project Project,
    IReadOnlyList<BookingPerson> Members,
    ProjectLink? Original,
    IReadOnlyList<ProjectLink> Rebuilds,
    bool CanChange,
    bool CanRebuild,
    bool IsMember);

/// <param name="AuthorName">Null when the author was removed ("anonymous").</param>
public sealed record ProjectVersionInfo(int Number, string Title, string Content, IReadOnlyList<ProjectItemSnapshot> Items, string? AuthorName, DateTime CreatedAt);

/// <summary>Versions of a project as the history shows them.</summary>
public sealed record ProjectHistory(ProjectLink Project, IReadOnlyList<ProjectVersionInfo> Versions, bool CanRestore);

/// <summary>
/// Reads and manages project pages. Reading follows the visibility (see <see cref="ProjectRules.CanRead"/>); members and holders of
/// <see cref="Permissions.ModerateProjects"/> change a project (see <see cref="ProjectRules.CanChange"/>). Changes are recorded in the event
/// log.
/// </summary>
public sealed class ProjectService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events)
{
    /// <summary>Whether the viewer may create projects and rebuilds.</summary>
    public Task<bool> MayCreateAsync(ClaimsPrincipal viewer, CancellationToken ct = default) => HasAsync(viewer, Permissions.CreateProjects, ct);

    /// <summary>Whether the navigation entry is shown: to signed-in users, and to visitors when a public project exists.</summary>
    public async Task<bool> ShowsEntryAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        if (UserId(viewer) is not null)
        {
            return true;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Projects.AnyAsync(p => p.Visibility == ProjectVisibility.Public, ct);
    }

    /// <summary>
    /// Readable projects whose title or text contains <paramref name="term"/> ignoring case (all for an empty term), newest change first;
    /// with <paramref name="onlyMine"/> only those the viewer is a member of, with <paramref name="memberId"/> only those of that member.
    /// </summary>
    public async Task<IReadOnlyList<ProjectSummary>> SearchAsync(ClaimsPrincipal viewer, string? term, bool onlyMine, string? memberId = null,
        CancellationToken ct = default)
    {
        var userId = UserId(viewer);
        if (onlyMine && userId is null)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = Readable(db.Projects.AsNoTracking(), userId);
        term = (term ?? "").Trim();
        if (term.Length > 0)
        {
            var pattern = "%" + EscapeLike(term) + "%";
            query = query.Where(p => EF.Functions.ILike(p.Title, pattern, "\\") || EF.Functions.ILike(p.PlainText, pattern, "\\"));
        }

        if (onlyMine)
        {
            query = query.Where(p => p.Members.Any(m => m.UserId == userId));
        }

        if (memberId is not null)
        {
            query = query.Where(p => p.Members.Any(m => m.UserId == memberId));
        }

        var projects = await query.OrderByDescending(p => p.UpdatedAt).ThenByDescending(p => p.Id)
            .Select(p => new { p.Id, p.Title, p.OriginalId, p.UpdatedAt, MemberIds = p.Members.Select(m => m.UserId).ToList() })
            .ToListAsync(ct);
        var originalIds = projects.Where(p => p.OriginalId is not null).Select(p => p.OriginalId!.Value).Distinct().ToList();
        var originals = await Readable(db.Projects.AsNoTracking(), userId).Where(p => originalIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => new ProjectLink(p.Id, p.Title), ct);
        var people = await PeopleAsync(db, projects.SelectMany(p => p.MemberIds), ct);
        return projects.Select(p => new ProjectSummary(p.Id, p.Title, Sorted(p.MemberIds, people),
            p.OriginalId is { } o ? originals.GetValueOrDefault(o) : null, p.UpdatedAt)).ToList();
    }

    /// <summary>The project <paramref name="id"/> if the viewer may read it.</summary>
    public async Task<(ProjectState State, ProjectView? View)> GetViewAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        var userId = UserId(viewer);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var project = await db.Projects.AsNoTracking().Include(p => p.Items.OrderBy(i => i.Position)).Include(p => p.Members)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null)
        {
            return (ProjectState.NotFound, null);
        }

        if (!ProjectRules.CanRead(project.Visibility, userId is not null))
        {
            return (userId is null ? ProjectState.SignInRequired : ProjectState.NotFound, null);
        }

        var memberIds = project.Members.Select(m => m.UserId).ToList();
        var people = await PeopleAsync(db, memberIds, ct);
        ProjectLink? original = null;
        if (project.OriginalId is { } originalId)
        {
            original = await Readable(db.Projects.AsNoTracking(), userId).Where(p => p.Id == originalId)
                .Select(p => new ProjectLink(p.Id, p.Title)).FirstOrDefaultAsync(ct);
        }

        var rebuilds = await Readable(db.Projects.AsNoTracking(), userId).Where(p => p.OriginalId == id)
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Select(p => new ProjectLink(p.Id, p.Title)).ToListAsync(ct);
        var moderator = await HasAsync(viewer, Permissions.ModerateProjects, ct);
        return (ProjectState.Found, new ProjectView(project, Sorted(memberIds, people), original, rebuilds,
            ProjectRules.CanChange(memberIds, userId, moderator), await MayCreateAsync(viewer, ct), userId is not null && memberIds.Contains(userId)));
    }

    /// <summary>The project with its items for the edit form; null if unknown or the viewer may not change it.</summary>
    public async Task<Project?> GetForEditAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var project = await db.Projects.AsNoTracking().Include(p => p.Items.OrderBy(i => i.Position)).Include(p => p.Members)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        return project is not null && await CanChangeAsync(viewer, project.Members.Select(m => m.UserId).ToList(), ct) ? project : null;
    }

    /// <summary>
    /// A new project prefilled with title, content and items of <paramref name="originalId"/>, for the rebuild form; null if the original is
    /// unknown, the viewer may not read it or may not create projects.
    /// </summary>
    public async Task<(Project Draft, ProjectLink Original)?> GetRebuildDraftAsync(ClaimsPrincipal viewer, int originalId, CancellationToken ct = default)
    {
        if (!await MayCreateAsync(viewer, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var original = await Readable(db.Projects.AsNoTracking(), UserId(viewer)).Include(p => p.Items.OrderBy(i => i.Position))
            .FirstOrDefaultAsync(p => p.Id == originalId, ct);
        if (original is null)
        {
            return null;
        }

        var draft = new Project
        {
            Title = original.Title,
            Content = original.Content,
            OriginalId = original.Id,
            Items = original.Items.Select(i => new ProjectItem { Name = i.Name, Description = i.Description, Count = i.Count, Url = i.Url }).ToList(),
        };
        return (draft, new ProjectLink(original.Id, original.Title));
    }

    /// <summary>The users <paramref name="ids"/> as the member field shows them, sorted by name.</summary>
    public async Task<List<BookingPerson>> PeopleAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var list = ids.ToList();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return Sorted(list, await PeopleAsync(db, list, ct));
    }

    /// <summary>Active users matching <paramref name="term"/>, for the member field.</summary>
    public async Task<List<BookingPerson>> SearchUsersAsync(string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await UserSearch.ActivePeopleAsync(db, normalized, ct);
    }

    /// <summary>
    /// Creates (<see cref="Project.Id"/> = 0, the actor becomes the first member; with <see cref="Project.OriginalId"/> a rebuild) or updates a
    /// project. <see cref="Project.Revision"/> of <paramref name="input"/> is the revision the user opened; a newer stored revision rejects the
    /// save. <see cref="Project.OriginalId"/> of an existing project is not changed.
    /// </summary>
    /// <param name="memberIds">
    /// The members after the save, as the form shows them; null keeps the members. A new project always has the actor as member. Without
    /// remaining members, the authors of all versions are removed.
    /// </param>
    public async Task<ProjectResult> SaveAsync(ClaimsPrincipal actor, Project input, IReadOnlyCollection<string>? memberIds = null,
        CancellationToken ct = default)
    {
        var userId = UserId(actor);
        var isNew = input.Id == 0;
        if (userId is null || (isNew && !await MayCreateAsync(actor, ct)))
        {
            return ProjectResult.Fail(ProjectIssueCode.NotAllowed);
        }

        // A copy: the form keeps what the user entered if the save is rejected.
        input = Copy(input);
        input.Content = WikiHtml.Sanitize(input.Content);
        var issues = ProjectRules.NormalizeAndValidate(input);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Project? entity = null;
        if (!isNew)
        {
            entity = await db.Projects.Include(p => p.Items).Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == input.Id, ct);
            if (entity is null)
            {
                return ProjectResult.Fail(ProjectIssueCode.NotFound);
            }

            if (!await CanChangeAsync(actor, entity.Members.Select(m => m.UserId).ToList(), ct))
            {
                return ProjectResult.Fail(ProjectIssueCode.NotAllowed);
            }

            if (entity.Revision != input.Revision)
            {
                return ProjectResult.Fail(ProjectIssueCode.ChangedMeanwhile);
            }
        }
        else if (input.OriginalId is { } originalId
                 && !await Readable(db.Projects, userId).AnyAsync(p => p.Id == originalId, ct))
        {
            return ProjectResult.Fail(ProjectIssueCode.NotFound);
        }

        var currentIds = entity?.Members.Select(m => m.UserId).ToList() ?? [];
        var desiredIds = (memberIds ?? currentIds).Distinct().ToList();
        if (isNew && !desiredIds.Contains(userId))
        {
            desiredIds.Insert(0, userId);
        }

        var addedIds = desiredIds.Except(currentIds).ToList();
        var removedIds = currentIds.Except(desiredIds).ToList();
        var added = new List<BookingPerson>();
        foreach (var id in addedIds)
        {
            if (!await db.Users.AnyAsync(u => u.Id == id && !u.IsDeactivated, ct) || await UserSearch.PersonAsync(db, id, ct) is not { } person)
            {
                issues.Add(new ProjectIssue(ProjectIssueCode.UserNotFound, ProjectFields.Members));
                break;
            }

            added.Add(person);
        }

        if (issues.Count > 0)
        {
            return new ProjectResult(issues);
        }

        var removed = new List<BookingPerson>();
        foreach (var id in removedIds)
        {
            removed.Add(await UserSearch.PersonAsync(db, id, ct) ?? new BookingPerson(id, id, null));
        }

        var now = clock.UtcNow;
        if (entity is null)
        {
            entity = new Project { OriginalId = input.OriginalId, CreatedAt = now };
            db.Projects.Add(entity);
        }

        var membersChanged = !isNew && (addedIds.Count > 0 || removedIds.Count > 0);
        entity.Members.RemoveAll(m => removedIds.Contains(m.UserId));
        entity.Members.AddRange(addedIds.Select(id => new ProjectMember { UserId = id, AddedAt = now }));

        var items = input.Items.Select(ProjectRules.Snapshot).ToList();
        var contentChanged = isNew || entity.Title != input.Title || entity.Content != input.Content
                             || !ProjectRules.SameItems(entity.Items.OrderBy(i => i.Position).Select(ProjectRules.Snapshot).ToList(), items);
        var pageChanged = contentChanged || entity.Visibility != input.Visibility;
        if (!pageChanged && !membersChanged)
        {
            // Nothing changed: keep the revision so other open forms stay valid, and record nothing.
            return new ProjectResult([], entity.Id);
        }

        if (pageChanged)
        {
            // Member changes alone keep the revision, like member changes outside the form.
            entity.Title = input.Title;
            entity.Content = input.Content;
            entity.PlainText = WikiHtml.ToPlainText(input.Content);
            entity.Visibility = input.Visibility;
            entity.Revision++;
        }

        if (contentChanged)
        {
            SetItems(db, entity, items);
            entity.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        if (contentChanged)
        {
            await AddVersionAsync(db, entity, userId, ct);
        }

        if (!isNew && entity.Members.Count == 0 && removedIds.Count > 0)
        {
            await AnonymizeAsync(db, [entity.Id], ct);
        }

        await tx.CommitAsync(ct);
        if (pageChanged)
        {
            var type = !isNew ? EventTypes.Projects.Changed : entity.OriginalId is null ? EventTypes.Projects.Created : EventTypes.Projects.Rebuilt;
            await RecordAsync(actor, type, entity);
        }

        foreach (var person in isNew ? added.Where(p => p.Id != userId) : added)
        {
            await RecordAsync(actor, EventTypes.Projects.MemberAdded, entity, person);
        }

        foreach (var person in removed)
        {
            await RecordAsync(actor, EventTypes.Projects.MemberRemoved, entity, person);
        }

        return new ProjectResult([], entity.Id);
    }

    private static Project Copy(Project p) => new()
    {
        Id = p.Id, Title = p.Title, Content = p.Content, Visibility = p.Visibility, OriginalId = p.OriginalId, Revision = p.Revision,
        Items = p.Items.Select(i => new ProjectItem { Name = i.Name, Description = i.Description, Count = i.Count, Url = i.Url }).ToList(),
    };

    private static void SetItems(ApplicationDbContext db, Project entity, IReadOnlyList<ProjectItemSnapshot> items)
    {
        db.RemoveRange(entity.Items);
        entity.Items.Clear();
        entity.Items.AddRange(items.Select((i, n) => new ProjectItem { Position = n, Name = i.Name, Description = i.Description, Count = i.Count, Url = i.Url }));
    }

    /// <summary>Versions of a project, newest first; null if unknown or the viewer may not read it.</summary>
    public async Task<ProjectHistory?> GetHistoryAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var project = await Readable(db.Projects.AsNoTracking(), UserId(viewer)).Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null)
        {
            return null;
        }

        var versions = await (from v in db.ProjectVersions.AsNoTracking()
                              where v.ProjectId == id
                              join u in db.Users on v.AuthorId equals u.Id into authors
                              from u in authors.DefaultIfEmpty()
                              orderby v.Number descending
                              select new { v.Number, v.Title, v.Content, v.Items, v.CreatedAt, u.UserName, u.FirstName, u.LastName, HasAuthor = u != null })
            .ToListAsync(ct);
        var canRestore = await CanChangeAsync(viewer, project.Members.Select(m => m.UserId).ToList(), ct);
        return new ProjectHistory(new ProjectLink(project.Id, project.Title),
            versions.Select(v => new ProjectVersionInfo(v.Number, v.Title, v.Content, v.Items,
                v.HasAuthor ? WikiService.AuthorName(v.UserName, v.FirstName, v.LastName) : null, v.CreatedAt)).ToList(),
            canRestore);
    }

    /// <summary>Sets title, content and items to those of version <paramref name="number"/>, kept as a new version by <paramref name="actor"/>.</summary>
    public async Task<ProjectResult> RestoreAsync(ClaimsPrincipal actor, int id, int number, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Projects.Include(p => p.Items).Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct) is not { } project
            || await db.ProjectVersions.AsNoTracking().FirstOrDefaultAsync(v => v.ProjectId == id && v.Number == number, ct) is not { } version)
        {
            return ProjectResult.Fail(ProjectIssueCode.NotFound);
        }

        if (!await CanChangeAsync(actor, project.Members.Select(m => m.UserId).ToList(), ct))
        {
            return ProjectResult.Fail(ProjectIssueCode.NotAllowed);
        }

        project.Title = version.Title;
        project.Content = WikiHtml.Sanitize(version.Content);
        project.PlainText = WikiHtml.ToPlainText(project.Content);
        SetItems(db, project, version.Items);
        project.Revision++;
        project.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await AddVersionAsync(db, project, UserId(actor), ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Projects.Restored, project);
        return new ProjectResult([], id);
    }

    /// <summary>Deletes a project with its items, members and versions; its rebuilds lose the link to it.</summary>
    public async Task<ProjectResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Projects.Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct) is not { } project)
        {
            return ProjectResult.Fail(ProjectIssueCode.NotFound);
        }

        if (!await CanChangeAsync(actor, project.Members.Select(m => m.UserId).ToList(), ct))
        {
            return ProjectResult.Fail(ProjectIssueCode.NotAllowed);
        }

        db.Projects.Remove(project);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Projects.Deleted, project);
        return new ProjectResult([], id);
    }

    /// <summary>Adds <paramref name="memberId"/> as member.</summary>
    public async Task<ProjectResult> AddMemberAsync(ClaimsPrincipal actor, int id, string memberId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Projects.Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct) is not { } project)
        {
            return ProjectResult.Fail(ProjectIssueCode.NotFound);
        }

        if (!await CanChangeAsync(actor, project.Members.Select(m => m.UserId).ToList(), ct))
        {
            return ProjectResult.Fail(ProjectIssueCode.NotAllowed);
        }

        if (project.Members.Any(m => m.UserId == memberId))
        {
            return ProjectResult.Fail(ProjectIssueCode.AlreadyMember, ProjectFields.Members);
        }

        if (!await db.Users.AnyAsync(u => u.Id == memberId && !u.IsDeactivated, ct)
            || await UserSearch.PersonAsync(db, memberId, ct) is not { } person)
        {
            return ProjectResult.Fail(ProjectIssueCode.UserNotFound, ProjectFields.Members);
        }

        project.Members.Add(new ProjectMember { UserId = memberId, AddedAt = clock.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Projects.MemberAdded, project, person);
        return new ProjectResult([], id);
    }

    /// <summary>
    /// Removes <paramref name="memberId"/> (the actor itself to leave). Without remaining members, the authors of all versions are removed.
    /// </summary>
    public async Task<ProjectResult> RemoveMemberAsync(ClaimsPrincipal actor, int id, string memberId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Projects.Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct) is not { } project)
        {
            return ProjectResult.Fail(ProjectIssueCode.NotFound);
        }

        if (!await CanChangeAsync(actor, project.Members.Select(m => m.UserId).ToList(), ct))
        {
            return ProjectResult.Fail(ProjectIssueCode.NotAllowed);
        }

        if (project.Members.FirstOrDefault(m => m.UserId == memberId) is not { } member)
        {
            return ProjectResult.Fail(ProjectIssueCode.NotMember, ProjectFields.Members);
        }

        var person = await UserSearch.PersonAsync(db, memberId, ct);
        project.Members.Remove(member);
        await db.SaveChangesAsync(ct);
        if (project.Members.Count == 0)
        {
            await AnonymizeAsync(db, [id], ct);
        }

        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Projects.MemberRemoved, project, person);
        return new ProjectResult([], id);
    }

    /// <summary>Removes the author of every version of <paramref name="projectIds"/> ("anonymous").</summary>
    internal static Task AnonymizeAsync(ApplicationDbContext db, IReadOnlyCollection<int> projectIds, CancellationToken ct) =>
        db.ProjectVersions.Where(v => projectIds.Contains(v.ProjectId) && v.AuthorId != null)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.AuthorId, (string?)null), ct);

    private async Task<bool> CanChangeAsync(ClaimsPrincipal viewer, IReadOnlyCollection<string> memberIds, CancellationToken ct) =>
        ProjectRules.CanChange(memberIds, UserId(viewer), await HasAsync(viewer, Permissions.ModerateProjects, ct));

    private async Task<bool> HasAsync(ClaimsPrincipal viewer, string permission, CancellationToken ct) =>
        UserId(viewer) is { } userId && await permissions.HasPermissionAsync(userId, permission, ct);

    /// <summary>Projects a viewer (null: not signed in) may read; see <see cref="ProjectRules.CanRead"/>.</summary>
    private static IQueryable<Project> Readable(IQueryable<Project> projects, string? userId) =>
        userId is null ? projects.Where(p => p.Visibility == ProjectVisibility.Public) : projects;

    private static string? UserId(ClaimsPrincipal viewer) => viewer.FindFirstValue(ClaimTypes.NameIdentifier);

    private async Task AddVersionAsync(ApplicationDbContext db, Project project, string? authorId, CancellationToken ct)
    {
        var last = await db.ProjectVersions.Where(v => v.ProjectId == project.Id).MaxAsync(v => (int?)v.Number, ct) ?? 0;
        db.ProjectVersions.Add(new ProjectVersion
        {
            ProjectId = project.Id,
            Number = last + 1,
            Title = project.Title,
            Content = project.Content,
            Items = project.Items.OrderBy(i => i.Position).Select(ProjectRules.Snapshot).ToList(),
            AuthorId = authorId,
            CreatedAt = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    private static async Task<Dictionary<string, BookingPerson>> PeopleAsync(ApplicationDbContext db, IEnumerable<string> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName }).ToListAsync(ct);
        return users.ToDictionary(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)));
    }

    private static List<BookingPerson> Sorted(IEnumerable<string> ids, IReadOnlyDictionary<string, BookingPerson> people) =>
        ids.Select(people.GetValueOrDefault).OfType<BookingPerson>().OrderBy(p => p.Display, StringComparer.CurrentCultureIgnoreCase).ToList();

    private static string EscapeLike(string term) =>
        term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    private Task RecordAsync(ClaimsPrincipal actor, string type, Project project, BookingPerson? member = null) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Projects, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Project, project.Id.ToString(CultureInfo.InvariantCulture), project.Title),
            member is null ? null : new Dictionary<string, string> { [EventDetailKeys.UserName] = member.UserName, [EventDetailKeys.UserId] = member.Id }));
}
