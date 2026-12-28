using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Projects;
using Slotter.Wiki;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// Projects arranged through <see cref="ProjectService"/>. Projects are created by their first member; members a step names but did
/// not arrange hold "Create projects". Projects are found by title; a rebuild with the same title as its original by
/// <see cref="Rebuild"/>.
/// </summary>
public sealed class ProjectData(SlotterDriver driver)
{
    private readonly Dictionary<string, int> _ids = [];

    /// <summary>Key of the rebuild of <paramref name="title"/> by <paramref name="userName"/>.</summary>
    public static string Rebuild(string title, string userName) => $"{title} (rebuild by {userName})";

    /// <summary><paramref name="userName"/> as principal, created with "Create projects" unless a step created it.</summary>
    public async Task<ClaimsPrincipal> MakerAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.CreateProjects], act: false);
        }

        return driver.Principal(userName);
    }

    public static ClaimsPrincipal Visitor => new(new ClaimsIdentity());

    public Task<TResult> WithAsync<TResult>(Func<ProjectService, Task<TResult>> action) => driver.WithAsync(action);

    public static Project New(string title, string content = "<p>Details follow.</p>", ProjectVisibility visibility = ProjectVisibility.Public,
        params ProjectItem[] items) =>
        new() { Title = title, Content = content, Visibility = visibility, Items = [.. items] };

    public static ProjectItem Item(string name, int count = 1, string? url = null) => new() { Name = name, Count = count, Url = url };

    /// <summary>Saves <paramref name="project"/> as <paramref name="userName"/>; a new project is remembered under <paramref name="key"/>.</summary>
    public async Task<ProjectResult> SaveAsync(Project project, string userName, string? key = null)
    {
        var actor = await MakerAsync(userName);
        var result = await WithAsync(s => s.SaveAsync(actor, project));
        if (result.Succeeded && project.Id == 0)
        {
            _ids[key ?? project.Title] = result.Id;
        }

        return result;
    }

    /// <summary>
    /// Creates <paramref name="title"/> as the first of <paramref name="members"/> and adds the others; without members it is created by
    /// "maker", who then leaves.
    /// </summary>
    public async Task<int> CreateAsync(string title, string content = "<p>Details follow.</p>",
        ProjectVisibility visibility = ProjectVisibility.Public, IReadOnlyList<string>? members = null, params ProjectItem[] items)
    {
        members ??= ["jdoe"];
        var creator = members.Count == 0 ? "maker" : members[0];
        var result = await SaveAsync(New(title, content, visibility, items), creator);
        Assert.True(result.Succeeded, $"Project \"{title}\" not saved: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        foreach (var member in members.Skip(1))
        {
            await AddMemberAsync(title, creator, member);
        }

        if (members.Count == 0)
        {
            Assert.True((await RemoveMemberAsync(title, creator, creator)).Succeeded);
        }

        return result.Id;
    }

    /// <summary>Rebuilds <paramref name="title"/> as <paramref name="userName"/>, under <paramref name="newTitle"/> if given.</summary>
    public async Task<ProjectResult> RebuildAsync(string title, string userName, string? newTitle = null,
        ProjectVisibility visibility = ProjectVisibility.Public)
    {
        var actor = await MakerAsync(userName);
        var draft = await WithAsync(s => s.GetRebuildDraftAsync(actor, Id(title)));
        Assert.NotNull(draft);
        var project = draft.Value.Draft;
        project.Visibility = visibility;
        if (newTitle is not null)
        {
            project.Title = newTitle;
        }

        return await SaveAsync(project, userName, newTitle ?? Rebuild(title, userName));
    }

    public async Task<ProjectResult> AddMemberAsync(string title, string actor, string member)
    {
        var principal = await MakerAsync(actor);
        await MakerAsync(member);
        return await WithAsync(s => s.AddMemberAsync(principal, Id(title), driver.User(member).Id));
    }

    public async Task<ProjectResult> RemoveMemberAsync(string title, string actor, string member)
    {
        var principal = await MakerAsync(actor);
        return await WithAsync(s => s.RemoveMemberAsync(principal, Id(title), driver.User(member).Id));
    }

    /// <summary>Changes <paramref name="title"/> as <paramref name="userName"/>, starting from the project as stored.</summary>
    public async Task<ProjectResult> ChangeAsync(string title, string userName, Action<Project> change)
    {
        var project = await StoredAsync(title);
        change(project);
        return await SaveAsync(project, userName);
    }

    public int Id(string key) =>
        _ids.TryGetValue(key, out var id) ? id : throw new InvalidOperationException($"Project \"{key}\" was not created by a step.");

    public bool Exists(string key) => _ids.ContainsKey(key);

    /// <summary>The stored project with items in order and members; not tracked.</summary>
    public async Task<Project> StoredAsync(string key)
    {
        var id = Id(key);
        await using var db = await driver.DbAsync();
        var project = await db.Projects.AsNoTracking().Include(p => p.Items.OrderBy(i => i.Position)).Include(p => p.Members)
            .SingleAsync(p => p.Id == id);
        return project;
    }

    public async Task<bool> StillExistsAsync(string key)
    {
        var id = Id(key);
        await using var db = await driver.DbAsync();
        return await db.Projects.AnyAsync(p => p.Id == id);
    }

    /// <summary>User names of the members of <paramref name="key"/>, sorted.</summary>
    public async Task<List<string>> MembersAsync(string key)
    {
        var id = Id(key);
        await using var db = await driver.DbAsync();
        return await db.ProjectMembers.Where(m => m.ProjectId == id).Join(db.Users, m => m.UserId, u => u.Id, (_, u) => u.UserName!)
            .OrderBy(n => n).ToListAsync();
    }

    /// <summary>Versions of <paramref name="key"/>, newest first, as a moderator sees them.</summary>
    public async Task<IReadOnlyList<ProjectVersionInfo>> VersionsAsync(string key)
    {
        if (!driver.HasUser("moderator"))
        {
            await driver.CreateUserAsync("moderator", [Permissions.ModerateProjects], act: false);
        }

        var history = await WithAsync(s => s.GetHistoryAsync(driver.Principal("moderator"), Id(key)));
        Assert.NotNull(history);
        return history.Versions;
    }

    /// <summary>The name the history shows for <paramref name="userName"/>.</summary>
    public string AuthorName(string userName)
    {
        var user = driver.User(userName);
        return WikiService.AuthorName(user.UserName, user.FirstName, user.LastName);
    }
}
