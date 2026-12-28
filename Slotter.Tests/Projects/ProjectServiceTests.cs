using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Projects;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Projects;

public sealed class ProjectServiceTests : BookingTestBase
{
    private static readonly ClaimsPrincipal Visitor = new(new ClaimsIdentity());

    private readonly ProjectService _service;

    public ProjectServiceTests()
    {
        _service = Scope.ServiceProvider.GetRequiredService<ProjectService>();
        F.Time.SetLocal(new DateTime(2027, 3, 10, 9, 0, 0));
    }

    /// <summary>Jdoe, Anna and Ben may create projects; Assistant moderates.</summary>
    private async Task SetUpAsync()
    {
        await InitAsync();
        var roles = F.Roles(Scope);
        var makers = (await roles.SaveAsync(Admin, null, "Makers", [Permissions.CreateProjects])).Id!;
        foreach (var user in new[] { Jdoe, Anna, Ben })
        {
            Assert.True((await roles.AddMemberAsync(Admin, makers, user.Id)).Succeeded);
        }

        var moderators = (await roles.SaveAsync(Admin, null, "Moderators", [Permissions.ModerateProjects])).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, moderators, Assistant.Id)).Succeeded);
    }

    private async Task<int> CreateAsync(ApplicationUser by, string title, string content = "<p>Cut from 3 mm plywood</p>",
        ProjectVisibility visibility = ProjectVisibility.Public, int? originalId = null, params ProjectItem[] items)
    {
        var result = await _service.SaveAsync(P(by), new Project
        {
            Title = title, Content = content, Visibility = visibility, OriginalId = originalId, Items = items.ToList(),
        });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id;
    }

    private async Task<Project> EditAsync(ApplicationUser by, int id) => (await _service.GetForEditAsync(P(by), id))!;

    private async Task<ProjectView> ViewAsync(ClaimsPrincipal viewer, int id) => (await _service.GetViewAsync(viewer, id)).View!;

    private async Task<IReadOnlyList<ProjectVersionInfo>> VersionsAsync(int id) => (await _service.GetHistoryAsync(Admin, id))!.Versions;

    [Fact]
    public async Task Creating_needs_the_permission()
    {
        await SetUpAsync();
        var result = await _service.SaveAsync(P(Assistant), new Project { Title = "Laser-cut box" });
        Assert.Equal(ProjectIssueCode.NotAllowed, Assert.Single(result.Errors).Code);
        Assert.False(await _service.MayCreateAsync(P(Assistant)));
        Assert.True(await _service.MayCreateAsync(P(Jdoe)));
        Assert.Equal(ProjectIssueCode.NotAllowed, Assert.Single((await _service.SaveAsync(Visitor, new Project { Title = "x" })).Errors).Code);
    }

    [Fact]
    public async Task Creator_is_the_only_member_and_content_is_sanitized()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box", "<p><strong>Sand the edges</strong></p><script>x()</script>",
            items: new ProjectItem { Name = "Plywood 3 mm", Count = 2, Url = "https://example.org/plywood" });

        var view = await ViewAsync(P(Jdoe), id);
        Assert.Equal(Jdoe.Id, Assert.Single(view.Members).Id);
        Assert.Equal("<p><strong>Sand the edges</strong></p>", view.Project.Content);
        var item = Assert.Single(view.Project.Items);
        Assert.Equal(("Plywood 3 mm", 2, "https://example.org/plywood"), (item.Name, item.Count, item.Url));
        Assert.True(view.CanChange && view.IsMember && view.CanRebuild);
    }

    [Fact]
    public async Task Invalid_items_are_rejected_and_the_input_stays()
    {
        await SetUpAsync();
        var input = new Project { Title = "Box", Items = [new ProjectItem { Name = " ", Url = "javascript:alert(1)" }] };

        var result = await _service.SaveAsync(P(Jdoe), input);

        Assert.Equal([ProjectIssueCode.ItemNameRequired, ProjectIssueCode.ItemUrlInvalid], result.Errors.Select(e => e.Code));
        Assert.Equal(" ", input.Items[0].Name);
    }

    [Fact]
    public async Task Visibility_decides_who_reads()
    {
        await SetUpAsync();
        var hidden = await CreateAsync(Jdoe, "Laser-cut box", visibility: ProjectVisibility.SignedIn);
        var open = await CreateAsync(Jdoe, "Printed enclosure");

        Assert.Equal(ProjectState.SignInRequired, (await _service.GetViewAsync(Visitor, hidden)).State);
        Assert.Equal(ProjectState.Found, (await _service.GetViewAsync(P(Anna), hidden)).State);
        Assert.Equal(ProjectState.Found, (await _service.GetViewAsync(Visitor, open)).State);
        Assert.Equal(ProjectState.NotFound, (await _service.GetViewAsync(P(Anna), 9999)).State);
        Assert.Equal(["Printed enclosure"], (await _service.SearchAsync(Visitor, null, false)).Select(p => p.Title));
        Assert.Null(await _service.GetHistoryAsync(Visitor, hidden));
        Assert.True(await _service.ShowsEntryAsync(Visitor));
        Assert.True(await _service.ShowsEntryAsync(P(Anna)));
    }

    [Fact]
    public async Task Entry_is_hidden_for_visitors_without_public_projects()
    {
        await SetUpAsync();
        await CreateAsync(Jdoe, "Laser-cut box", visibility: ProjectVisibility.SignedIn);
        Assert.False(await _service.ShowsEntryAsync(Visitor));
    }

    [Fact]
    public async Task Added_members_edit_and_others_do_not()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");

        var notMember = await EditAsync(AdminUser, id);
        notMember.Content = "<p>Changed by anna</p>";
        Assert.Equal(ProjectIssueCode.NotAllowed, Assert.Single((await _service.SaveAsync(P(Anna), notMember)).Errors).Code);
        Assert.Null(await _service.GetForEditAsync(P(Anna), id));
        Assert.Equal(ProjectIssueCode.NotAllowed, Assert.Single((await _service.AddMemberAsync(P(Anna), id, Anna.Id)).Errors).Code);

        Assert.True((await _service.AddMemberAsync(P(Jdoe), id, Anna.Id)).Succeeded);
        Assert.Equal(ProjectIssueCode.AlreadyMember, Assert.Single((await _service.AddMemberAsync(P(Jdoe), id, Anna.Id)).Errors).Code);
        Assert.Equal(ProjectIssueCode.UserNotFound, Assert.Single((await _service.AddMemberAsync(P(Jdoe), id, "missing")).Errors).Code);
        var project = await EditAsync(Anna, id);
        project.Content = "<p>Changed by anna</p>";
        Assert.True((await _service.SaveAsync(P(Anna), project)).Succeeded);

        // Members have the same rights: anna removes jdoe.
        Assert.True((await _service.RemoveMemberAsync(P(Anna), id, Jdoe.Id)).Succeeded);
        Assert.Equal(ProjectIssueCode.NotMember, Assert.Single((await _service.RemoveMemberAsync(P(Anna), id, Jdoe.Id)).Errors).Code);
        Assert.Equal([Anna.Id], (await ViewAsync(P(Anna), id)).Members.Select(m => m.Id));
    }

    [Fact]
    public async Task Moderators_change_any_project()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");

        var project = await EditAsync(Assistant, id);
        project.Title = "Moderated";
        Assert.True((await _service.SaveAsync(P(Assistant), project)).Succeeded);
        Assert.True((await _service.AddMemberAsync(P(Assistant), id, Ben.Id)).Succeeded);
        Assert.True((await ViewAsync(P(Assistant), id)).CanChange);
        Assert.False((await ViewAsync(P(Assistant), id)).CanRebuild);
        Assert.True((await _service.DeleteAsync(P(Assistant), id)).Succeeded);
    }

    [Fact]
    public async Task Last_member_leaving_keeps_the_project_and_removes_all_authors()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");
        Assert.True((await _service.AddMemberAsync(P(Jdoe), id, Anna.Id)).Succeeded);
        var project = await EditAsync(Anna, id);
        project.Content = "<p>By anna</p>";
        Assert.True((await _service.SaveAsync(P(Anna), project)).Succeeded);

        // Names stay while members remain.
        Assert.True((await _service.RemoveMemberAsync(P(Jdoe), id, Jdoe.Id)).Succeeded);
        Assert.Equal(["Anna Berg", "John Doe"], (await VersionsAsync(id)).Select(v => v.AuthorName));

        Assert.True((await _service.RemoveMemberAsync(P(Anna), id, Anna.Id)).Succeeded);

        var view = await ViewAsync(P(Anna), id);
        Assert.Empty(view.Members);
        Assert.False(view.CanChange);
        Assert.All(await VersionsAsync(id), v => Assert.Null(v.AuthorName));
        Assert.Equal(ProjectIssueCode.NotAllowed, Assert.Single((await _service.DeleteAsync(P(Anna), id)).Errors).Code);
        Assert.True((await ViewAsync(P(Assistant), id)).CanChange);
    }

    [Fact]
    public async Task Rebuild_copies_title_content_and_items_and_links_the_original()
    {
        await SetUpAsync();
        var original = await CreateAsync(Jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood 3 mm", Count = 2 });

        var draft = (await _service.GetRebuildDraftAsync(P(Anna), original))!.Value;
        Assert.Equal(("Laser-cut box", "<p>Cut from 3 mm plywood</p>", "Plywood 3 mm"), (draft.Draft.Title, draft.Draft.Content, Assert.Single(draft.Draft.Items).Name));
        // The original is public; the rebuild starts with the default visibility.
        Assert.Equal(ProjectVisibility.SignedIn, draft.Draft.Visibility);
        var result = await _service.SaveAsync(P(Anna), draft.Draft);
        Assert.True(result.Succeeded);

        var rebuild = await ViewAsync(P(Anna), result.Id);
        Assert.Equal((Anna.Id, original), (Assert.Single(rebuild.Members).Id, rebuild.Original!.Id));
        Assert.Single(await VersionsAsync(result.Id));
        Assert.Equal([result.Id], (await ViewAsync(P(Ben), original)).Rebuilds.Select(r => r.Id));
        var listed = (await _service.SearchAsync(P(Ben), null, false)).Single(p => p.Id == result.Id);
        Assert.Equal(original, listed.Original!.Id);

        // A rebuild of a rebuild links to its direct original.
        var second = (await _service.GetRebuildDraftAsync(P(Ben), result.Id))!.Value;
        second.Draft.Title = "Laser-cut box v3";
        var third = await _service.SaveAsync(P(Ben), second.Draft);
        Assert.Equal(result.Id, (await ViewAsync(P(Ben), third.Id)).Original!.Id);
        Assert.Null(await _service.GetRebuildDraftAsync(P(Assistant), original));
    }

    [Fact]
    public async Task Original_of_a_rebuild_is_shown_only_when_readable()
    {
        await SetUpAsync();
        var original = await CreateAsync(Jdoe, "Laser-cut box", visibility: ProjectVisibility.SignedIn);
        var rebuild = await CreateAsync(Anna, "Laser-cut box v2", originalId: original);

        Assert.Null((await ViewAsync(Visitor, rebuild)).Original);
        Assert.Null((await _service.SearchAsync(Visitor, null, false)).Single().Original);
        Assert.Null(await _service.GetRebuildDraftAsync(Visitor, original));
        Assert.Equal(ProjectIssueCode.NotFound,
            Assert.Single((await _service.SaveAsync(P(Anna), new Project { Title = "x", OriginalId = 9999 })).Errors).Code);
    }

    [Fact]
    public async Task Deleting_the_original_keeps_rebuilds_without_link()
    {
        await SetUpAsync();
        var original = await CreateAsync(Jdoe, "Laser-cut box");
        var rebuild = await CreateAsync(Anna, "Laser-cut box v2", originalId: original);

        Assert.True((await _service.DeleteAsync(P(Jdoe), original)).Succeeded);

        Assert.Null((await ViewAsync(P(Anna), rebuild)).Original);
        Assert.Equal(ProjectState.NotFound, (await _service.GetViewAsync(P(Anna), original)).State);
        Assert.Equal(ProjectIssueCode.NotFound, Assert.Single((await _service.DeleteAsync(P(Jdoe), original)).Errors).Code);
    }

    [Fact]
    public async Task Search_finds_title_and_text_newest_first_and_own_projects()
    {
        await SetUpAsync();
        await CreateAsync(Jdoe, "Laser-cut box", "<p>Uses <strong>plywood</strong></p>");
        F.Time.Advance(TimeSpan.FromHours(1));
        await CreateAsync(Anna, "Printed enclosure", "<p>PETG</p>");
        F.Time.Advance(TimeSpan.FromHours(1));
        await CreateAsync(Anna, "Plywood shelf", "<p>Text</p>");

        Assert.Equal(["Plywood shelf", "Laser-cut box"], (await _service.SearchAsync(P(Ben), " plywood ", false)).Select(p => p.Title));
        Assert.Empty(await _service.SearchAsync(P(Ben), "strong", false));
        Assert.Empty(await _service.SearchAsync(P(Ben), "50%", false));
        Assert.Equal(["Plywood shelf", "Printed enclosure"], (await _service.SearchAsync(P(Anna), null, true)).Select(p => p.Title));
        Assert.Empty(await _service.SearchAsync(Visitor, null, true));
        Assert.Equal(["Anna Berg"], (await _service.SearchAsync(P(Ben), "PETG", false)).Single().Members.Select(m => m.FullName));
    }

    [Fact]
    public async Task Versions_are_kept_for_title_content_and_item_changes_only()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");

        var project = await EditAsync(Jdoe, id);
        project.Visibility = ProjectVisibility.SignedIn;
        Assert.True((await _service.SaveAsync(P(Jdoe), project)).Succeeded);
        Assert.Single(await VersionsAsync(id));

        project = await EditAsync(Jdoe, id);
        project.Items.Add(new ProjectItem { Name = "Screws", Count = 4 });
        Assert.True((await _service.SaveAsync(P(Jdoe), project)).Succeeded);

        project = await EditAsync(Jdoe, id);
        project.Content = "<p>Second</p>";
        Assert.True((await _service.SaveAsync(P(Jdoe), project)).Succeeded);

        var versions = await VersionsAsync(id);
        Assert.Equal([3, 2, 1], versions.Select(v => v.Number));
        Assert.Equal("Screws", Assert.Single(versions[1].Items).Name);
        Assert.Empty(versions[2].Items);
    }

    [Fact]
    public async Task Restore_sets_title_content_and_items_as_a_new_version()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood", Count = 2 });
        Assert.True((await _service.AddMemberAsync(P(Jdoe), id, Anna.Id)).Succeeded);
        var project = await EditAsync(Jdoe, id);
        project.Title = "Box";
        project.Content = "<p>Other</p>";
        project.Items.Clear();
        Assert.True((await _service.SaveAsync(P(Jdoe), project)).Succeeded);

        Assert.Equal(ProjectIssueCode.NotAllowed, Assert.Single((await _service.RestoreAsync(P(Ben), id, 1)).Errors).Code);
        Assert.Equal(ProjectIssueCode.NotFound, Assert.Single((await _service.RestoreAsync(P(Anna), id, 9)).Errors).Code);
        Assert.True((await _service.RestoreAsync(P(Anna), id, 1)).Succeeded);

        var view = await ViewAsync(P(Anna), id);
        Assert.Equal(("Laser-cut box", "<p>Cut from 3 mm plywood</p>", "Plywood"), (view.Project.Title, view.Project.Content, Assert.Single(view.Project.Items).Name));
        var newest = (await VersionsAsync(id))[0];
        Assert.Equal((3, "Anna Berg"), (newest.Number, newest.AuthorName));
        var history = (await _service.GetHistoryAsync(P(Ben), id))!;
        Assert.False(history.CanRestore);
        Assert.True((await _service.GetHistoryAsync(P(Anna), id))!.CanRestore);
    }

    [Fact]
    public async Task Concurrent_change_is_rejected()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");
        Assert.True((await _service.AddMemberAsync(P(Jdoe), id, Anna.Id)).Succeeded);
        var byJdoe = await EditAsync(Jdoe, id);
        var byAnna = await EditAsync(Anna, id);
        byAnna.Content = "<p>Anna</p>";
        Assert.True((await _service.SaveAsync(P(Anna), byAnna)).Succeeded);

        byJdoe.Content = "<p>Jdoe</p>";
        Assert.Equal(ProjectIssueCode.ChangedMeanwhile, Assert.Single((await _service.SaveAsync(P(Jdoe), byJdoe)).Errors).Code);
        Assert.Equal(ProjectIssueCode.NotFound, Assert.Single((await _service.SaveAsync(P(Jdoe), new Project { Id = 9999, Title = "x" })).Errors).Code);
    }

    [Fact]
    public async Task Deleted_accounts_leave_projects_and_become_anonymous()
    {
        await SetUpAsync();
        var shared = await CreateAsync(Jdoe, "Laser-cut box");
        Assert.True((await _service.AddMemberAsync(P(Jdoe), shared, Anna.Id)).Succeeded);
        var alone = await CreateAsync(Anna, "Printed enclosure");
        var project = await EditAsync(Assistant, alone);
        project.Content = "<p>By the moderator</p>";
        Assert.True((await _service.SaveAsync(P(Assistant), project)).Succeeded);
        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();

        Assert.True((await users.DeleteAsync(Admin, Jdoe.Id, true)).Succeeded);
        Assert.Equal([Anna.Id], (await ViewAsync(P(Anna), shared)).Members.Select(m => m.Id));
        Assert.Null(Assert.Single(await VersionsAsync(shared)).AuthorName);

        Assert.True((await users.DeleteAsync(Admin, Anna.Id, true)).Succeeded);
        Assert.Empty((await ViewAsync(P(Ben), alone)).Members);
        Assert.All(await VersionsAsync(alone), v => Assert.Null(v.AuthorName));
    }

    [Fact]
    public async Task Changes_are_logged()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");
        var rebuild = await CreateAsync(Anna, "Laser-cut box v2", originalId: id);
        Assert.True((await _service.AddMemberAsync(P(Jdoe), id, Anna.Id)).Succeeded);
        Assert.True((await _service.RemoveMemberAsync(P(Jdoe), id, Anna.Id)).Succeeded);
        var project = await EditAsync(Jdoe, id);
        project.Content = "<p>New</p>";
        Assert.True((await _service.SaveAsync(P(Jdoe), project)).Succeeded);
        Assert.True((await _service.RestoreAsync(P(Jdoe), id, 1)).Succeeded);
        Assert.True((await _service.DeleteAsync(P(Anna), rebuild)).Succeeded);

        var logged = (await F.EventsAsync()).Where(e => e.Category == EventCategory.Projects).ToList();
        Assert.Equal(
            [EventTypes.Projects.Created, EventTypes.Projects.Rebuilt, EventTypes.Projects.MemberAdded, EventTypes.Projects.MemberRemoved,
             EventTypes.Projects.Changed, EventTypes.Projects.Restored, EventTypes.Projects.Deleted],
            logged.OrderBy(e => e.Id).Select(e => e.Type));
        var added = logged.Single(e => e.Type == EventTypes.Projects.MemberAdded);
        Assert.Equal(("Laser-cut box", "anna"), (added.SubjectName, added.Details[EventDetailKeys.UserName]));
    }

    [Fact]
    public async Task Save_without_change_keeps_the_revision_and_records_nothing()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood 3 mm", Count = 2 });
        var other = await EditAsync(Jdoe, id);

        Assert.True((await _service.SaveAsync(P(Jdoe), await EditAsync(Jdoe, id))).Succeeded);

        other.Content = "<p>Cut from 4 mm plywood</p>";
        Assert.True((await _service.SaveAsync(P(Jdoe), other)).Succeeded);
        Assert.Equal([EventTypes.Projects.Created, EventTypes.Projects.Changed],
            (await F.EventsAsync()).Where(e => e.Category == EventCategory.Projects).OrderBy(e => e.Id).Select(e => e.Type));
    }

    [Fact]
    public async Task Deactivated_accounts_cannot_be_added()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == Anna.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsDeactivated, true));
        }

        var result = await _service.AddMemberAsync(P(Jdoe), id, Anna.Id);
        Assert.Equal(new ProjectIssue(ProjectIssueCode.UserNotFound, ProjectFields.Members), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Search_is_limited_to_the_projects_of_a_member()
    {
        await SetUpAsync();
        await CreateAsync(Jdoe, "Laser-cut box");
        await CreateAsync(Anna, "Printed enclosure");
        await CreateAsync(Anna, "Private shelf", visibility: ProjectVisibility.SignedIn);

        Assert.Equal(["Laser-cut box"], (await _service.SearchAsync(P(Ben), null, false, Jdoe.Id)).Select(p => p.Title));
        Assert.Equal(["Printed enclosure"], (await _service.SearchAsync(Visitor, null, false, Anna.Id)).Select(p => p.Title));
        Assert.Empty(await _service.SearchAsync(P(Jdoe), null, true, Anna.Id));
    }

    [Fact]
    public async Task Form_saves_member_changes_with_the_page()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");

        var project = await EditAsync(Jdoe, id);
        Assert.True((await _service.SaveAsync(P(Jdoe), project, [Jdoe.Id, Anna.Id])).Succeeded);
        var stored = await EditAsync(Jdoe, id);
        Assert.Equal(new[] { Anna.Id, Jdoe.Id }.Order(), stored.Members.Select(m => m.UserId).Order());
        // Member changes alone add no version.
        Assert.Single(await VersionsAsync(id));

        stored.Content = "<p>New</p>";
        Assert.True((await _service.SaveAsync(P(Jdoe), stored, [Anna.Id])).Succeeded);
        Assert.Equal([Anna.Id], (await EditAsync(Anna, id)).Members.Select(m => m.UserId));
        Assert.Equal(2, (await VersionsAsync(id)).Count);

        Assert.Equal(
            [EventTypes.Projects.Created, EventTypes.Projects.MemberAdded, EventTypes.Projects.Changed, EventTypes.Projects.MemberRemoved],
            (await F.EventsAsync()).Where(e => e.Category == EventCategory.Projects).OrderBy(e => e.Id).Select(e => e.Type));
    }

    [Fact]
    public async Task Form_without_members_anonymizes_and_rejects_unknown_users()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box");

        var rejected = await _service.SaveAsync(P(Jdoe), await EditAsync(Jdoe, id), [Jdoe.Id, "missing"]);
        Assert.Equal(new ProjectIssue(ProjectIssueCode.UserNotFound, ProjectFields.Members), Assert.Single(rejected.Errors));

        Assert.True((await _service.SaveAsync(P(Jdoe), await EditAsync(Jdoe, id), [])).Succeeded);
        Assert.Empty((await ViewAsync(P(Ben), id)).Members);
        Assert.All(await VersionsAsync(id), v => Assert.Null(v.AuthorName));
    }

    [Fact]
    public async Task New_project_always_has_its_creator_as_member()
    {
        await SetUpAsync();
        var result = await _service.SaveAsync(P(Jdoe), new Project { Title = "Laser-cut box", Content = "<p>Box</p>" }, [Anna.Id]);
        Assert.True(result.Succeeded);
        Assert.Equal(new[] { Anna.Id, Jdoe.Id }.Order(), (await EditAsync(Jdoe, result.Id)).Members.Select(m => m.UserId).Order());
        Assert.Equal([EventTypes.Projects.Created, EventTypes.Projects.MemberAdded],
            (await F.EventsAsync()).Where(e => e.Category == EventCategory.Projects).OrderBy(e => e.Id).Select(e => e.Type));
    }

    [Fact]
    public async Task User_search_needs_two_characters()
    {
        await SetUpAsync();
        Assert.Empty(await _service.SearchUsersAsync("a"));
        Assert.Contains(await _service.SearchUsersAsync("ann"), p => p.Id == Anna.Id);
    }

    [Fact]
    public async Task Deleting_a_project_removes_its_versions_and_members()
    {
        await SetUpAsync();
        var id = await CreateAsync(Jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood" });
        Assert.True((await _service.DeleteAsync(P(Jdoe), id)).Succeeded);

        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        Assert.False(await db.ProjectVersions.AnyAsync(v => v.ProjectId == id));
        Assert.False(await db.ProjectMembers.AnyAsync(m => m.ProjectId == id));
    }
}
