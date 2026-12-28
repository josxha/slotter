using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Projects;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Project pages in the browser. Projects are arranged by <see cref="ProjectData"/>: created by "jdoe" unless a step names another
/// member; named users that no step arranged hold "Create projects".
/// </summary>
[Binding]
[Scope(Feature = "projects-ui")]
public sealed class ProjectUiSteps(SlotterDriver driver, NavigationSteps navigation, ProjectData projects)
{
    private static ILocator Link(ILocator scope, string name) => scope.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    private static string Href(int id) => "/projects/" + id.ToString(CultureInfo.InvariantCulture);

    // --- Arrange ---

    [Given(@"^only a project visible to all signed-in users$")]
    public Task SignedInOnly() => projects.CreateAsync("Laser-cut box", visibility: ProjectVisibility.SignedIn);

    [Given(@"^the public project ""([^""]+)"" and its public rebuild ""([^""]+)""$")]
    public async Task WithRebuild(string title, string rebuild)
    {
        await projects.CreateAsync(title);
        Assert.True((await projects.RebuildAsync(title, "anna", rebuild)).Succeeded);
    }

    [Given(@"^the public project ""([^""]+)"" with the item ""([^""]+)"", count (\d+) and web link `([^`]+)`$")]
    public Task WithItem(string title, string name, int count, string url) => projects.CreateAsync(title, items: ProjectData.Item(name, count, url));

    [Given(@"^the (?:public )?project ""([^""]+)"" with member ""(\w+)""$")]
    public Task WithMember(string title, string member) => projects.CreateAsync(title, members: [member]);

    [Given(@"^the public project ""([^""]+)"" with content ""([^""]+)""$")]
    public Task WithContent(string title, string content) => projects.CreateAsync(title, $"<p>{content}</p>");

    [Given(@"^the public project ""([^""]+)"" with versions by ""(\w+)"" and ""(\w+)"", ""\w+"" last$")]
    public async Task Versions(string title, string first, string last)
    {
        await projects.CreateAsync(title, members: [first, last]);
        Assert.True((await projects.ChangeAsync(title, last, p => p.Content = "<p>Cut from 4 mm plywood</p>")).Succeeded);
    }

    // --- List ---

    [Then(@"^""([^""]+)"" is shown as rebuild of ""([^""]+)""$")]
    public async Task ShownAsRebuild(string rebuild, string original)
    {
        var page = await driver.PageAsync();
        var row = page.GetByTestId("project-card").Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = rebuild, Exact = true }) });
        await Expect(row.GetByTestId("project-rebuild-of")).ToContainTextAsync(original);
        await Expect(page.GetByTestId("project-card").Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = original, Exact = true }) }).GetByTestId("project-rebuild-of"))
            .ToHaveCountAsync(0);
    }

    [Given(@"^the public projects ""([^""]+)"" with member ""(\w+)"" and ""([^""]+)"" with member ""(\w+)""$")]
    public async Task TwoProjects(string first, string firstMember, string second, string secondMember)
    {
        await projects.CreateAsync(first, members: [firstMember]);
        await projects.CreateAsync(second, members: [secondMember]);
    }

    [When(@"^""(\w+)"" filters `/projects` by member ""(\w+)""$")]
    public async Task FiltersByMember(string userName, string member)
    {
        await navigation.UserOpens(userName, "/projects");
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("project-card")).ToHaveCountAsync(2);
        await page.GetByTestId("project-member-filter").FillAsync(member);
        await page.GetByRole(AriaRole.Option).Filter(new() { HasText = member }).ClickAsync();
    }

    [Then(@"^only ""([^""]+)"" is shown$")]
    public async Task OnlyShown(string title)
    {
        var cards = (await driver.PageAsync()).GetByTestId("project-card");
        await Expect(cards).ToHaveCountAsync(1);
        await Expect(Link(cards, title)).ToBeVisibleAsync();
    }

    [Then(@"^""New project"" is not offered$")]
    public async Task NewNotOffered()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("project-search")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("project-new")).ToHaveCountAsync(0);
    }

    // --- Project page ---

    [When(@"^""(\w+)"" opens the project page ""([^""]+)""$")]
    public Task OpensPage(string userName, string title) => navigation.UserOpens(userName, Href(projects.Id(title)));

    [Then(@"^a link to ""([^""]+)"" is shown$")]
    public async Task RebuildLinkShown(string title) =>
        await Expect(Link((await driver.PageAsync()).GetByTestId("project-rebuilds"), title)).ToHaveAttributeAsync("href", new Regex(@"projects/\d+$"));

    [Then(@"^""([^""]+)"" is shown with count (\d+) and a link to `([^`]+)`$")]
    public async Task ItemShown(string name, int count, string url)
    {
        var row = (await driver.PageAsync()).GetByTestId("project-item");
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.Locator("td").Nth(0)).ToHaveTextAsync(name);
        await Expect(row.Locator("td").Nth(2)).ToHaveTextAsync(count.ToString(CultureInfo.InvariantCulture));
        await Expect(row.Locator($"a[href='{url}']")).ToBeVisibleAsync();
    }

    [Then(@"^no edit action is offered$")]
    public async Task NoEdit()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("project-content")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("project-edit")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("project-delete")).ToHaveCountAsync(0);
    }

    // --- Form ---

    [When(@"^""(\w+)"" saves the new project ""([^""]+)"" with content ""([^""]+)"" on `/projects/new`$")]
    public async Task SavesNew(string userName, string title, string content)
    {
        await navigation.UserOpens(userName, "/projects/new");
        var page = await driver.PageAsync();
        var editor = page.Locator(".rz-html-editor-content");
        await Expect(editor).ToBeVisibleAsync();
        await page.GetByTestId("project-title-field").FillAsync(title);
        await editor.ClickAsync();
        await page.Keyboard.TypeAsync(content);
        await page.GetByTestId("project-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/projects/\d+$"));
    }

    [Then(@"^the project page ""([^""]+)"" shows ""([^""]+)""$")]
    public async Task PageShows(string title, string text)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("project-title")).ToHaveTextAsync(title);
        await Expect(page.GetByTestId("project-content")).ToContainTextAsync(text);
    }

    [When(@"^""(\w+)"" opens the rebuild form of ""([^""]+)""$")]
    public Task OpensRebuild(string userName, string title) => navigation.UserOpens(userName, Href(projects.Id(title)) + "/rebuild");

    [Then(@"^the content field contains ""([^""]+)""$")]
    public async Task ContentFieldContains(string text) =>
        await Expect((await driver.PageAsync()).Locator(".rz-html-editor-content")).ToContainTextAsync(text);

    // --- Members ---

    [When(@"^""(\w+)"" adds ""(\w+)"" in the form of ""([^""]+)"" and saves$")]
    public async Task AddsMember(string userName, string member, string title)
    {
        await projects.MakerAsync(member);
        await navigation.UserOpens(userName, Href(projects.Id(title)) + "/edit");
        var page = await driver.PageAsync();
        await page.GetByTestId("project-add-member").FillAsync(member);
        await page.GetByRole(AriaRole.Option).Filter(new() { HasText = member }).ClickAsync();
        await Expect(page.GetByTestId("project-member")).ToHaveCountAsync(2);
        await page.GetByTestId("project-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/projects/\d+$"));
    }

    [Then(@"^the project page ""([^""]+)"" shows ""(\w+)"" as member$")]
    public async Task ShownAsMember(string title, string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("project-title")).ToHaveTextAsync(title);
        await Expect(page.GetByTestId("project-member").Filter(new() { HasText = userName })).ToHaveCountAsync(1);
        await Expect(page.GetByTestId("project-member")).ToHaveCountAsync(2);
    }

    // --- History ---

    [When(@"^""(\w+)"" opens the history of ""([^""]+)""$")]
    public Task OpensHistory(string userName, string title) => navigation.UserOpens(userName, Href(projects.Id(title)) + "/history");

    [Then(@"^the version by ""(\w+)"" is listed first$")]
    public async Task ListedFirst(string userName)
    {
        var rows = (await driver.PageAsync()).GetByTestId("project-history-list").Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.First).ToContainTextAsync(projects.AuthorName(userName));
        await Expect(rows.Nth(1)).Not.ToContainTextAsync(projects.AuthorName(userName));
    }
}
