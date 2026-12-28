using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Wiki;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Wiki pages in the browser. Pages are arranged by <see cref="WikiData"/>; "admin" and "assistant" hold "Manage wiki", "jdoe" holds
/// "Book resources".
/// </summary>
[Binding]
[Scope(Feature = "wiki-ui")]
public sealed class WikiUiSteps(SlotterDriver driver, NavigationSteps navigation, WikiData wiki)
{
    private IDownload? _download;

    private static ILocator Link(ILocator scope, string name) => scope.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    // --- Arrange ---

    [Given(@"^(?:only )?a page for role ""(\w+)""$")]
    public Task ForRole(string role) => wiki.CreateAsync("Staff area", role: role);

    [Given(@"^a public page$")]
    public Task Public() => wiki.CreateAsync("Laser cutter");

    [Given(@"^the pages ""([^""]+)"" and its child ""([^""]+)"", both public$")]
    public async Task WithChild(string parent, string child)
    {
        await wiki.CreateAsync(parent);
        await wiki.CreateAsync(child, parent: parent);
    }

    [Given(@"^a public page ""([^""]+)"" whose content contains ""([^""]+)""$")]
    public Task WithText(string title, string text) => wiki.CreateAsync(title, $"<p>{text}</p>");

    [Given(@"^a page with address `([^`]+)` for role ""(\w+)""$")]
    public Task AddressForRole(string address, string role) => wiki.CreateAsync("Staff area", address: address, role: role);

    [Given(@"^a public page ""([^""]+)"" with address `([^`]+)`$")]
    public Task WithAddress(string title, string address) => wiki.CreateAsync(title, address: address);

    [Given(@"^the page ""([^""]+)"" with versions by ""(\w+)"" and ""(\w+)"", ""\w+"" last$")]
    public async Task Versions(string title, string first, string last)
    {
        await wiki.CreateAsync(title, author: first);
        Assert.True((await wiki.ChangeAsync(title, p => p.Content = "<p>Wear goggles</p>", last)).Succeeded);
    }

    [Given(@"^the public page ""([^""]+)"" under the resource ""([^""]+)""$")]
    public Task UnderResource(string title, string resource) => wiki.CreateAsync(title, resource: resource);

    [Given(@"^the resource ""([^""]+)""$")]
    public Task Resource(string name) => driver.CreateResourceAsync(name);

    [Given(@"^the resource ""([^""]+)"" with the description ""([^""]+)"" and a slot length of (\d+) minutes$")]
    public Task ResourceWith(string name, string description, int minutes) =>
        driver.CreateResourceAsync(name, configure: r => (r.Description, r.SlotMinutes) = (description, minutes));

    [Given(@"^the public pages ""([^""]+)"" with content ""([^""]+)"" and its child ""([^""]+)""$")]
    public async Task SectionWithChild(string parent, string text, string child)
    {
        await wiki.CreateAsync(parent, $"<p>{text}</p>");
        await wiki.CreateAsync(child, parent: parent);
    }

    // --- Sections, page menu and search ---

    [Then(@"^the card ""([^""]+)"" shows ""([^""]+)"" and a link to ""([^""]+)""$")]
    public async Task CardShows(string title, string text, string child)
    {
        var page = await driver.PageAsync();
        var card = page.GetByTestId("wiki-section").Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = title, Exact = true }) });
        await Expect(card).ToHaveCountAsync(1);
        await Expect(card).ToContainTextAsync(text);
        await Expect(Link(card, child)).ToBeVisibleAsync();
    }

    [Then(@"^the card ""([^""]+)"" shows a link to ""([^""]+)""$")]
    public async Task CardLinks(string title, string link)
    {
        var page = await driver.PageAsync();
        var card = page.GetByTestId("wiki-section").Filter(new() { HasText = title });
        await Expect(card.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })).ToBeVisibleAsync();
        await Expect(Link(card, link)).ToBeVisibleAsync();
    }

    [Then(@"^the page menu shows ""([^""]+)"" below ""([^""]+)""$")]
    public async Task ShownBelow(string child, string parent)
    {
        var page = await driver.PageAsync();
        var nodes = page.GetByTestId("wiki-page-tree").GetByTestId("wiki-node");
        ILocator Named(string name) => page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
        var parentNode = nodes.Filter(new() { Has = Named(parent) }).First;
        await Expect(Link(parentNode.GetByTestId("wiki-node"), child)).ToBeVisibleAsync();
        // Only the parent's node holds both links: the child's node does not contain the parent.
        await Expect(nodes.Filter(new() { Has = Named(child) }).Filter(new() { Has = Named(parent) })).ToHaveCountAsync(1);
    }

    [When(@"^""(\w+)"" searches for ""([^""]+)"" on `/wiki`$")]
    public async Task Searches(string userName, string term)
    {
        await navigation.UserOpens(userName, "/wiki");
        var page = await driver.PageAsync();
        await page.GetByLabel(driver.Text("Wiki_Search"), new() { Exact = true }).FillAsync(term);
    }

    [Then(@"^""([^""]+)"" is shown as result$")]
    public async Task ShownAsResult(string title) =>
        await Expect(Link((await driver.PageAsync()).GetByTestId("wiki-results"), title)).ToBeVisibleAsync();

    // --- Page view ---

    [Then(@"^""([^""]+)"" is shown as parent with a link to `/([^`]+)`$")]
    public async Task ShownAsParent(string title, string path) =>
        await Expect(Link((await driver.PageAsync()).GetByTestId("wiki-parents"), title)).ToHaveAttributeAsync("href", new Regex($"^/?{Regex.Escape(path)}$"));

    [When(@"^""(\w+)"" without ""\w+"" opens `([^`]+)`$")]
    public Task OpensWithout(string userName, string path) => navigation.UserOpens(userName, path);

    [Then(@"^the ""page not found"" notice is shown$")]
    public async Task NotFoundShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("wiki-not-found")).ToHaveTextAsync(driver.Text("Wiki_NotFound"));
        await Expect(page.GetByTestId("wiki-content")).ToHaveCountAsync(0);
    }

    // --- Export ---

    [When(@"^""(\w+)"" chooses ""([^""]+)"" on `([^`]+)`$")]
    public async Task Chooses(string userName, string action, string path)
    {
        await navigation.UserOpens(userName, path);
        var page = await driver.PageAsync();
        _download = await page.RunAndWaitForDownloadAsync(() => Link(page.Locator("body"), action).ClickAsync());
    }

    private async Task<byte[]> DownloadedAsync()
    {
        await using var stream = await _download!.CreateReadStreamAsync();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }

    [Then(@"^the file `([^`]+)` is downloaded$")]
    public async Task FileDownloaded(string name)
    {
        Assert.Equal(name, _download!.SuggestedFilename);
        Assert.StartsWith("# ", System.Text.Encoding.UTF8.GetString(await DownloadedAsync()));
    }

    [Then(@"^a ZIP file is downloaded$")]
    public async Task ZipDownloaded()
    {
        Assert.EndsWith(".zip", _download!.SuggestedFilename);
        using var zip = new ZipArchive(new MemoryStream(await DownloadedAsync()));
        Assert.Contains(zip.Entries, e => e.FullName == "index.md");
    }

    // --- Edit ---

    [When(@"^an authorized user saves the new public page ""([^""]+)"" with content ""([^""]+)""$")]
    public async Task SavesNew(string title, string content)
    {
        await navigation.AuthorizedUserOpens("/wiki/new");
        var page = await driver.PageAsync();
        var editor = page.GetByTestId("wiki-editor").Locator(".rz-html-editor-content");
        await Expect(editor).ToBeVisibleAsync();
        await page.GetByLabel(driver.Text("Wiki_Form_Title"), new() { Exact = false }).First.FillAsync(title);
        await editor.ClickAsync();
        await page.Keyboard.TypeAsync(content);
        await page.GetByRole(AriaRole.Radio, new() { Name = driver.Text("Wiki_Audience_Public") }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Wiki_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/wiki/{Regex.Escape(WikiRules.AddressFrom(title))}$"));
    }

    [Then(@"^`([^`]+)` shows ""([^""]+)""$")]
    public async Task Shows(string path, string text)
    {
        var page = await driver.GotoAsync(path);
        await Expect(page.GetByTestId("wiki-content")).ToContainTextAsync(text);
    }

    // --- History ---

    [Then(@"^the version by ""(\w+)"" is listed first$")]
    public async Task ListedFirst(string userName)
    {
        var rows = (await driver.PageAsync()).GetByTestId("wiki-history").Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.First).ToContainTextAsync(wiki.AuthorName(userName));
        await Expect(rows.Nth(1)).Not.ToContainTextAsync(wiki.AuthorName(userName));
    }

    // --- Resource overview ---

    [When(@"^""(\w+)"" opens the overview page of ""([^""]+)""$")]
    public Task OpensOverview(string userName, string resource) => navigation.UserOpens(userName, $"/wiki/resources/{driver.Resource(resource)}");

    [When(@"^a visitor who is not signed in opens the overview page of ""([^""]+)""$")]
    public Task VisitorOpensOverview(string resource) => driver.GotoAsync($"/wiki/resources/{driver.Resource(resource)}");

    [Then(@"^""([^""]+)"" and the slot length ""([^""]+)"" are shown$")]
    public async Task OverviewShown(string description, string slot)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("wiki-resource-description")).ToContainTextAsync(description);
        var row = page.GetByTestId("wiki-resource-rules").Locator("tr").Filter(new() { HasText = driver.Text("Res_Form_SlotMinutes") });
        await Expect(row).ToContainTextAsync(slot);
    }
}
