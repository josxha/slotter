using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Components.Pages.Projects;
using Slotter.EventLog;
using Slotter.Projects;
using Slotter.Resources;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Projects through <see cref="ProjectService"/>, arranged by <see cref="ProjectData"/>. "a user" is "jdoe"; named users that no step
/// arranged hold "Create projects".
/// </summary>
[Binding]
[Scope(Feature = "projects")]
public sealed class ProjectSteps(SlotterDriver driver, ProjectData projects, ServiceSteps service)
{
    private const string Title = "Laser-cut box";

    private ProjectResult? _result;
    private string? _title;
    private ProjectState? _state;
    private ProjectView? _view;
    private IReadOnlyList<ProjectSummary>? _found;
    private readonly Dictionary<string, Project> _open = [];

    private static string Paragraph(string text) => $"<p>{text}</p>";

    private async Task SaveAsync(Project project, string userName = "jdoe")
    {
        _title = project.Title;
        _result = await projects.SaveAsync(project, userName);
    }

    private void ExpectRejected(ProjectIssueCode code, string field)
    {
        Assert.False(_result!.Succeeded, "The project was saved.");
        Assert.Contains(_result.Errors, e => e.Code == code && e.Field == field);
    }

    private void ExpectSaved() =>
        Assert.True(_result!.Succeeded, $"Not saved: {string.Join(", ", _result.Errors.Select(e => e.Code))}");

    private async Task ExpectAuthorsAsync(string key, string? expected)
    {
        var versions = await projects.VersionsAsync(key);
        Assert.NotEmpty(versions);
        var localizer = driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        Assert.All(versions, v => Assert.Equal(expected, ServiceSteps.InEnglish(() => ProjectText.Author(v.AuthorName, localizer))));
    }

    // --- Arrange ---

    [Given(@"^the project ""([^""]+)"" with (?:member|the only member) ""(\w+)""$")]
    public Task WithMember(string title, string member) => projects.CreateAsync(title, members: [member]);

    [Given(@"^the project ""([^""]+)"" with members ""(\w+)"" and ""(\w+)""$")]
    public Task WithMembers(string title, string first, string second) => projects.CreateAsync(title, members: [first, second]);

    [Given(@"^the project ""([^""]+)"" with members ""(\w+)"" and ""(\w+)"" and a version by ""\w+""$")]
    public Task WithMembersAndVersion(string title, string first, string second) => WithMembers(title, first, second);

    [Given(@"^the project ""([^""]+)"" visible to all signed-in users$")]
    public Task SignedInOnly(string title) => projects.CreateAsync(title, visibility: ProjectVisibility.SignedIn);

    [Given(@"^the project ""([^""]+)"" with one version$")]
    public Task OneVersion(string title) => projects.CreateAsync(title);

    [Given(@"^the public project ""([^""]+)"" with member ""(\w+)"" and content ""([^""]+)""$")]
    public Task WithContent(string title, string member, string content) => projects.CreateAsync(title, Paragraph(content), members: [member]);

    [Given(@"^the public project ""([^""]+)"" whose content contains ""([^""]+)""$")]
    public Task ContentContains(string title, string text) => projects.CreateAsync(title, Paragraph($"Cut from 3 mm {text}"));

    [Given(@"^the public projects ""([^""]+)"" with member ""(\w+)"" and ""([^""]+)"" with member ""(\w+)""$")]
    public async Task TwoProjects(string first, string firstMember, string second, string secondMember)
    {
        await projects.CreateAsync(first, members: [firstMember]);
        await projects.CreateAsync(second, members: [secondMember]);
    }

    [Given(@"^the public project ""([^""]+)"" and its public rebuild by ""(\w+)""$")]
    [Given(@"^the project ""([^""]+)"" and its rebuild by ""(\w+)""$")]
    public async Task WithRebuild(string title, string userName)
    {
        await projects.CreateAsync(title);
        Assert.True((await projects.RebuildAsync(title, userName)).Succeeded);
    }

    [Given(@"^the project ""([^""]+)"" visible to all signed-in users and its public rebuild$")]
    public async Task HiddenOriginal(string title)
    {
        await projects.CreateAsync(title, visibility: ProjectVisibility.SignedIn);
        Assert.True((await projects.RebuildAsync(title, "anna")).Succeeded);
    }

    [Given(@"^the project ""([^""]+)"" whose first version contains ""([^""]+)"" and whose current content does not$")]
    public async Task ChangedAfterFirst(string title, string text)
    {
        await projects.CreateAsync(title, Paragraph($"Cut from 3 mm {text}"), members: ["jdoe", "anna"]);
        Assert.True((await projects.ChangeAsync(title, "anna", p => p.Content = Paragraph("Cut from cardboard"))).Succeeded);
    }

    [Given(@"^""(\w+)"" and ""(\w+)"", both members, open the project ""([^""]+)"" for editing$")]
    public async Task BothOpen(string first, string second, string title)
    {
        await projects.CreateAsync(title, members: [first, second]);
        foreach (var userName in new[] { first, second })
        {
            var actor = await projects.MakerAsync(userName);
            _open[userName] = (await projects.WithAsync(s => s.GetForEditAsync(actor, projects.Id(title))))!;
        }

        _title = title;
    }

    // --- Permissions and data ---

    [When(@"^""(\w+)"" creates a project page$")]
    public Task CreatesPage(string userName) => SaveAsync(ProjectData.New(Title), userName);

    [Then(@"^the creation is rejected$")]
    public void CreationRejected() => ExpectRejected(ProjectIssueCode.NotAllowed, ProjectFields.General);

    [When(@"^a user saves a project page without title$")]
    public Task WithoutTitle() => SaveAsync(ProjectData.New(" "));

    [Then(@"^the save is rejected with the message that the title is required$")]
    public void TitleRequired() => ExpectRejected(ProjectIssueCode.TitleRequired, ProjectFields.Title);

    [When(@"^a project page whose content contains a script element and a bold ""([^""]+)"" is saved$")]
    public Task WithScript(string text) => SaveAsync(ProjectData.New(Title, $"<p><script>alert(1)</script><strong>{text}</strong></p>"));

    [Then(@"^the stored content contains the bold ""([^""]+)"" and no script$")]
    public async Task ScriptRemoved(string text)
    {
        ExpectSaved();
        var content = (await projects.StoredAsync(_title!)).Content;
        Assert.Contains($"<strong>{text}</strong>", content);
        Assert.DoesNotContain("script", content, StringComparison.OrdinalIgnoreCase);
    }

    // --- Bill of materials ---

    [When(@"^""(\w+)"" saves the project ""([^""]+)"" with the item ""([^""]+)"", count (\d+) and web link `([^`]+)`$")]
    public Task SavesWithItem(string userName, string title, string name, int count, string url) =>
        SaveAsync(ProjectData.New(title, items: ProjectData.Item(name, count, url)), userName);

    [Then(@"^the bill of materials of ""([^""]+)"" contains ""([^""]+)"" with count (\d+) and web link `([^`]+)`$")]
    public async Task ItemStored(string title, string name, int count, string url)
    {
        ExpectSaved();
        var item = Assert.Single((await projects.StoredAsync(title)).Items);
        Assert.Equal((name, count, url), (item.Name, item.Count, item.Url));
    }

    [When(@"^""(\w+)"" saves a project with an item whose web link is `([^`]+)`$")]
    public Task InvalidLink(string userName, string url) => SaveAsync(ProjectData.New(Title, items: ProjectData.Item("Plywood 3 mm", 1, url)), userName);

    [Then(@"^the save is rejected with a message at the web link$")]
    public void LinkRejected() => ExpectRejected(ProjectIssueCode.ItemUrlInvalid, ProjectFields.Item(0, ProjectFields.ItemUrl));

    [When(@"^""(\w+)"" saves a project with an item without name$")]
    public Task ItemWithoutName(string userName) => SaveAsync(ProjectData.New(Title, items: ProjectData.Item(" ")), userName);

    [Then(@"^the save is rejected with the message that the name is required$")]
    public void NameRequired() => ExpectRejected(ProjectIssueCode.ItemNameRequired, ProjectFields.Item(0, ProjectFields.ItemName));

    // --- Visibility ---

    [When(@"^a visitor who is not signed in opens the project page ""([^""]+)""$")]
    public async Task VisitorOpens(string title) => _state = (await projects.WithAsync(s => s.GetViewAsync(ProjectData.Visitor, projects.Id(title)))).State;

    /// <summary>The project page shows the sign-in page for this state.</summary>
    [Then(@"^the sign-in page is shown$")]
    public void SignInShown() => Assert.Equal(ProjectState.SignInRequired, _state);

    // --- Members ---

    [When(@"^""(\w+)"" creates the project ""([^""]+)""$")]
    public Task CreatesProject(string userName, string title) => SaveAsync(ProjectData.New(title), userName);

    [Then(@"^""(\w+)"" is the only member of ""([^""]+)""$")]
    public async Task OnlyMemberOf(string userName, string title)
    {
        ExpectSaved();
        Assert.Equal([userName], await projects.MembersAsync(title));
    }

    [Given(@"^""(\w+)"" adds ""(\w+)"" as member$")]
    [When(@"^""(\w+)"" adds ""(\w+)"" as member$")]
    public async Task AddsMember(string actor, string member)
    {
        _title ??= Title;
        _result = await projects.AddMemberAsync(Title, actor, member);
        ExpectSaved();
    }

    [When(@"^""(\w+)"" changes the content of ""([^""]+)""$")]
    [When(@"^""(\w+)"", who holds ""Create projects"", changes the content of ""([^""]+)""$")]
    public async Task ChangesContent(string userName, string title)
    {
        _title = title;
        _result = await projects.ChangeAsync(title, userName, p => p.Content = Paragraph("Cut from 4 mm plywood"));
    }

    [Then(@"^the change is saved$")]
    public void ChangeSaved() => ExpectSaved();

    [Then(@"^the change is rejected$")]
    public void ChangeRejected() => ExpectRejected(ProjectIssueCode.NotAllowed, ProjectFields.General);

    [When(@"^""(\w+)"" leaves ""([^""]+)""$")]
    public async Task Leaves(string userName, string title)
    {
        _title = title;
        _result = await projects.RemoveMemberAsync(title, userName, userName);
        ExpectSaved();
    }

    [Then(@"^""([^""]+)"" exists without members$")]
    public async Task WithoutMembers(string title)
    {
        _title = title;
        Assert.True(await projects.StillExistsAsync(title));
        Assert.Empty(await projects.MembersAsync(title));
    }

    [Then(@"^its versions show the author ""anonymous""$")]
    public Task Anonymous() => ExpectAuthorsAsync(_title!, "anonymous");

    [Then(@"^the version shows the author ""(\w+)""$")]
    public async Task VersionAuthor(string userName)
    {
        var version = Assert.Single(await projects.VersionsAsync(_title!));
        Assert.Equal(projects.AuthorName(userName), version.AuthorName);
    }

    // --- Rebuilds ---

    [When(@"^""(\w+)"" rebuilds ""([^""]+)""$")]
    public async Task Rebuilds(string userName, string title)
    {
        _title = title;
        _result = await projects.RebuildAsync(title, userName);
        ExpectSaved();
    }

    [Then(@"^a new project ""([^""]+)"" with the only member ""(\w+)"" and content ""([^""]+)"" exists$")]
    public async Task RebuildExists(string title, string userName, string content)
    {
        var key = ProjectData.Rebuild(title, userName);
        var rebuild = await projects.StoredAsync(key);
        Assert.NotEqual(projects.Id(title), rebuild.Id);
        Assert.Equal(title, rebuild.Title);
        Assert.Contains(content, rebuild.Content);
        Assert.Equal([userName], await projects.MembersAsync(key));
    }

    [Then(@"^it is a rebuild of the original ""([^""]+)""$")]
    public async Task IsRebuildOf(string title) =>
        Assert.Equal(projects.Id(title), (await projects.StoredAsync(ProjectData.Rebuild(title, "anna"))).OriginalId);

    [When(@"^""(\w+)"" asks for the rebuilds of ""([^""]+)""$")]
    public async Task AsksForRebuilds(string userName, string title)
    {
        _title = title;
        var viewer = await projects.MakerAsync(userName);
        (_state, _view) = await projects.WithAsync(s => s.GetViewAsync(viewer, projects.Id(title)));
    }

    [Then(@"^the rebuild by ""(\w+)"" is offered$")]
    public void RebuildOffered(string userName)
    {
        Assert.Equal(ProjectState.Found, _state);
        Assert.Equal([projects.Id(ProjectData.Rebuild(_title!, userName))], _view!.Rebuilds.Select(r => r.Id));
    }

    [When(@"^a visitor who is not signed in opens the rebuild$")]
    public async Task VisitorOpensRebuild() =>
        (_state, _view) = await projects.WithAsync(s => s.GetViewAsync(ProjectData.Visitor, projects.Id(ProjectData.Rebuild(Title, "anna"))));

    [Then(@"^no link to the original is shown$")]
    public void NoOriginal()
    {
        Assert.Equal(ProjectState.Found, _state);
        Assert.NotNull(_view!.Project.OriginalId);
        Assert.Null(_view.Original);
    }

    // --- Search ---

    [When(@"^""(\w+)"" searches projects for ""([^""]+)""$")]
    public async Task Searches(string userName, string term)
    {
        var viewer = await projects.MakerAsync(userName);
        _found = await projects.WithAsync(s => s.SearchAsync(viewer, term, onlyMine: false));
    }

    [When(@"^""(\w+)"" searches (?:her|his|their) own projects without search term$")]
    public async Task SearchesOwn(string userName)
    {
        var viewer = await projects.MakerAsync(userName);
        _found = await projects.WithAsync(s => s.SearchAsync(viewer, null, onlyMine: true));
    }

    [When(@"^""(\w+)"" searches the projects of member ""(\w+)"" without search term$")]
    public async Task SearchesMember(string userName, string member)
    {
        var viewer = await projects.MakerAsync(userName);
        var memberId = (await projects.MakerAsync(member)).FindFirstValue(ClaimTypes.NameIdentifier);
        _found = await projects.WithAsync(s => s.SearchAsync(viewer, null, onlyMine: false, memberId));
    }

    [Then(@"^the result is ""([^""]+)""$")]
    public void Result(string title) => Assert.Equal([title], _found!.Select(p => p.Title));

    // --- Versions and restore ---

    [When(@"^""(\w+)"" changes its content$")]
    public Task ChangesItsContent(string userName) => ChangesContent(userName, Title);

    [When(@"^""(\w+)"" changes only its visibility$")]
    public async Task ChangesVisibility(string userName)
    {
        _title = Title;
        _result = await projects.ChangeAsync(Title, userName, p => p.Visibility = ProjectVisibility.SignedIn);
        ExpectSaved();
    }

    [Then(@"^the project has two versions and the newest has the author ""(\w+)""$")]
    public async Task TwoVersions(string userName)
    {
        ExpectSaved();
        var versions = await projects.VersionsAsync(_title!);
        Assert.Equal(2, versions.Count);
        Assert.Equal(projects.AuthorName(userName), versions[0].AuthorName);
    }

    [Then(@"^the project has one version$")]
    public async Task OneVersionOnly() => Assert.Single(await projects.VersionsAsync(_title!));

    [When(@"^""(\w+)"" restores the first version$")]
    public async Task Restores(string userName)
    {
        _title = Title;
        var actor = await projects.MakerAsync(userName);
        _result = await projects.WithAsync(s => s.RestoreAsync(actor, projects.Id(Title), 1));
        ExpectSaved();
    }

    [Then(@"^the current content contains ""([^""]+)""$")]
    public async Task CurrentContains(string text) => Assert.Contains(text, (await projects.StoredAsync(_title!)).Content);

    [Then(@"^the newest version has the author ""(\w+)""$")]
    public async Task NewestAuthor(string userName) =>
        Assert.Equal(projects.AuthorName(userName), (await projects.VersionsAsync(_title!))[0].AuthorName);

    // --- Concurrent changes ---

    [Given(@"^""(\w+)"" saves it$")]
    [When(@"^""(\w+)"" saves it$")]
    public async Task SavesOpen(string userName)
    {
        var project = _open[userName];
        project.Content = Paragraph($"Changed by {userName}");
        _result = await projects.SaveAsync(project, userName);
    }

    [Then(@"^the save is rejected with the message that the page was changed in the meantime$")]
    public void ChangedMeanwhile() => ExpectRejected(ProjectIssueCode.ChangedMeanwhile, ProjectFields.General);

    // --- Delete ---

    [When(@"^a member deletes ""([^""]+)""$")]
    public async Task MemberDeletes(string title)
    {
        var actor = await projects.MakerAsync("jdoe");
        Assert.True((await projects.WithAsync(s => s.DeleteAsync(actor, projects.Id(title)))).Succeeded);
        _title = title;
    }

    [Then(@"^the rebuild by ""(\w+)"" still exists and is no rebuild$")]
    public async Task RebuildKept(string userName)
    {
        Assert.False(await projects.StillExistsAsync(_title!));
        Assert.Null((await projects.StoredAsync(ProjectData.Rebuild(_title!, userName))).OriginalId);
    }

    // --- Deleted accounts ---

    [When(@"^the account ""(\w+)"" is deleted$")]
    public async Task AccountDeleted(string userName)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, false))).Succeeded);
    }

    [Then(@"^""([^""]+)"" exists with the only member ""(\w+)""$")]
    public async Task ExistsWithMember(string title, string userName)
    {
        Assert.True(await projects.StillExistsAsync(title));
        Assert.Equal([userName], await projects.MembersAsync(title));
    }

    // --- Event log ---

    [Then(@"^the event log contains ""Project member added"" with ""([^""]+)"" and ""(\w+)""$")]
    public async Task MemberAddedLogged(string title, string userName)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Projects && e.Type == EventTypes.Projects.MemberAdded);
        Assert.Equal(("jdoe", title), (entry.ActorName, entry.SubjectName));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains($"added {userName} to project {title}"));
    }
}
