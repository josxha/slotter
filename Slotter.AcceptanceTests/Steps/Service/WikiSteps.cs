using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Components.Pages.Wiki;
using Slotter.EventLog;
using Slotter.Resources;
using Slotter.Users;
using Slotter.Wiki;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Wiki pages through <see cref="WikiService"/> and <see cref="WikiExport"/>. "a user" is <see cref="WikiData.Editor"/> with
/// "Manage wiki"; "admin", "assistant" and "authorized" hold "Manage wiki" too; other named users hold "Book resources".
/// </summary>
[Binding]
[Scope(Feature = "wiki")]
public sealed class WikiSteps(SlotterDriver driver, WikiData wiki, ServiceSteps service)
{
    private WikiResult? _result;
    private string? _title;
    private IReadOnlyList<WikiPageLink>? _found;
    private WikiPageState? _state;
    private IReadOnlyList<WikiPageLink>? _offered;
    private WikiFile? _file;
    private readonly Dictionary<string, WikiPage> _open = [];

    private string Issue(WikiIssue issue) =>
        ServiceSteps.InEnglish(() => WikiText.Issue(issue, driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>()));

    private async Task SaveAsync(WikiPage page, string author = WikiData.Editor)
    {
        _title = page.Title;
        _result = await wiki.SaveAsync(page, author);
    }

    private void ExpectRejected(WikiIssueCode code, string field)
    {
        Assert.False(_result!.Succeeded, "The page was saved.");
        Assert.Contains(_result.Errors, e => e.Code == code && e.Field == field);
    }

    private static WikiPage New(string title, string content = "<p>Details follow.</p>", string address = "") =>
        new() { Title = title, Content = content, Address = address, Audience = WikiAudience.Public };

    private async Task<string> StoredContentAsync()
    {
        Assert.True(_result!.Succeeded, "The page was not saved.");
        return (await wiki.StoredAsync(_title!)).Content;
    }

    // --- Page data ---

    [When(@"^a user saves a page without title$")]
    public Task WithoutTitle() => SaveAsync(New(" ", address: "rules"));

    [Then(@"^the save is rejected with the message that the title is required$")]
    public void TitleRequired() => ExpectRejected(WikiIssueCode.TitleRequired, WikiFields.Title);

    [Given(@"^a page ""([^""]+)""$")]
    public Task APage(string title) => wiki.CreateAsync(title);

    [When(@"^a user saves another page titled ""([^""]+)""$")]
    public Task SavesAnother(string title) => SaveAsync(New(title));

    [Then(@"^the save is rejected with the message that the title is already in use$")]
    public void TitleTaken() => ExpectRejected(WikiIssueCode.TitleTaken, WikiFields.Title);

    // --- Page address ---

    [When(@"^a user creates the page ""([^""]+)"" without address$")]
    public Task CreatesWithoutAddress(string title) => SaveAsync(New(title));

    [Then(@"^the page has the address `([^`]+)`$")]
    public async Task HasAddress(string address)
    {
        Assert.True(_result!.Succeeded, "The page was not saved.");
        Assert.Equal(address, _result.Address);
        Assert.Equal(address, await wiki.AddressAsync(_title!));
    }

    [When(@"^a user creates a page with the address `([^`]+)`$")]
    public Task CreatesWithAddress(string address) => SaveAsync(New("Laser cutter", address: address));

    [Then(@"^the save is rejected with a message at the address$")]
    public void AddressRejected()
    {
        Assert.False(_result!.Succeeded, "The page was saved.");
        Assert.Contains(_result.Errors, e => e.Field == WikiFields.Address);
    }

    [Given(@"^the page ""([^""]+)"" with address `([^`]+)`$")]
    public async Task PageWithAddress(string title, string address)
    {
        await wiki.CreateAsync(title, address: address);
        _title = title;
    }

    [When(@"^a user renames it to ""([^""]+)""$")]
    public async Task Renames(string title)
    {
        _result = await wiki.ChangeAsync(_title!, p => p.Title = title);
        _title = title;
    }

    [Then(@"^the page still has the address `([^`]+)`$")]
    public async Task StillHasAddress(string address)
    {
        Assert.True(_result!.Succeeded, "The page was not saved.");
        Assert.Equal(address, await wiki.AddressAsync(_title!));
    }

    [When(@"^a user changes its address to `([^`]+)`$")]
    public async Task ChangesAddress(string address) => _result = await wiki.ChangeAsync(_title!, p => p.Address = address);

    [Then(@"^no page has the address `([^`]+)`$")]
    public async Task NoPageWithAddress(string address) => Assert.Null(await wiki.WithAsync(s => s.GetForEditAsync(address)));

    // --- Content formatting ---

    [When(@"^a page whose content contains a script element and a bold ""([^""]+)"" is saved$")]
    public Task WithScript(string text) => SaveAsync(New("Laser cutter", $"<p><strong>{text}</strong></p><script>alert(1)</script>"));

    [Then(@"^the stored content contains the bold ""([^""]+)"" and no script$")]
    public async Task BoldWithoutScript(string text)
    {
        var content = await StoredContentAsync();
        Assert.Contains($"<strong>{text}</strong>", content);
        Assert.DoesNotContain("script", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert", content);
    }

    [When(@"^a page with a link to `([^`]+)` and text ""([^""]+)"" is saved$")]
    public Task WithLink(string target, string text) => SaveAsync(New("Machines", $"<p>See <a href=\"{target}\">{text}</a></p>"));

    [Then(@"^the stored content links ""([^""]+)"" to `([^`]+)`$")]
    public async Task Links(string text, string target) => Assert.Contains($"<a href=\"{target}\">{text}</a>", await StoredContentAsync());

    [Then(@"^the stored content contains the text ""([^""]+)"" without a link$")]
    public async Task TextWithoutLink(string text)
    {
        var content = await StoredContentAsync();
        Assert.Contains(text, content);
        Assert.DoesNotContain("<a", content);
        Assert.DoesNotContain("javascript", content);
    }

    [When(@"^a page with an image of `([^`]+)` is saved$")]
    public Task WithImage(string source) => SaveAsync(New("Machines", $"<p>Look: <img src=\"{source}\" alt=\"Machine\"></p>"));

    [Then(@"^the stored content contains no image$")]
    public async Task NoImage()
    {
        var content = await StoredContentAsync();
        Assert.Contains("Look:", content);
        Assert.DoesNotContain("<img", content);
    }

    // --- Page hierarchy ---

    [Given(@"^the page ""([^""]+)"" is the parent of ""([^""]+)""$")]
    [Given(@"^the page ""([^""]+)"" with the child page ""([^""]+)""$")]
    public async Task Parent(string parent, string child)
    {
        await wiki.CreateAsync(parent);
        await wiki.CreateAsync(child, parent: parent);
    }

    [When(@"^a user sets ""([^""]+)"" as parent of ""([^""]+)""$")]
    public async Task SetsParent(string parent, string child)
    {
        var parentId = await wiki.IdAsync(parent);
        _result = await wiki.ChangeAsync(child, p => p.ParentId = parentId);
    }

    [Then(@"^the save is rejected with a message at the parent page$")]
    public void ParentRejected() => ExpectRejected(WikiIssueCode.ParentCycle, WikiFields.Parent);

    // --- Page audience ---

    [Given(@"^a page (?:only )?for role ""(\w+)""$")]
    public async Task ForRole(string role)
    {
        await wiki.CreateAsync("Staff area", role: role);
        _title = "Staff area";
    }

    [When(@"^""(\w+)"" without ""\w+"" searches for its title$")]
    public async Task SearchesTitle(string userName)
    {
        var viewer = await wiki.ReaderAsync(userName);
        _found = await wiki.WithAsync(s => s.SearchAsync(viewer, _title!));
    }

    [Then(@"^the page is not found$")]
    [Then(@"^no page is found$")]
    public void NotFound() => Assert.Empty(_found!);

    [Given(@"^a page ""([^""]+)"" for role ""(\w+)"" with the public child page ""([^""]+)""$")]
    public async Task RestrictedWithChild(string title, string role, string child)
    {
        await wiki.CreateAsync(title, role: role);
        await wiki.CreateAsync(child, parent: title);
    }

    [When(@"^a visitor who is not signed in opens the address of ""([^""]+)""$")]
    public async Task VisitorOpens(string title)
    {
        var address = await wiki.AddressAsync(title);
        _state = (await wiki.WithAsync(s => s.GetViewAsync(WikiData.Visitor, address))).State;
    }

    /// <summary>The page component shows the sign-in page for this state.</summary>
    [Then(@"^the sign-in page is shown$")]
    public void SignInShown() => Assert.Equal(WikiPageState.SignInRequired, _state);

    // --- Deleted roles ---

    [When(@"^role ""(\w+)"" is deleted$")]
    public async Task RoleDeleted(string role)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<RoleService, RoleResult>(s => s.DeleteAsync(admin, driver.RoleId(role)))).Succeeded);
    }

    [Then(@"^""(\w+)"" cannot read the page$")]
    public async Task CannotRead(string userName)
    {
        var viewer = await wiki.ReaderAsync(userName);
        var address = await wiki.AddressAsync(_title!);
        Assert.Equal(WikiPageState.NotFound, (await wiki.WithAsync(s => s.GetViewAsync(viewer, address))).State);
        Assert.Empty(await wiki.WithAsync(s => s.SearchAsync(viewer, _title!)));
        var stored = await wiki.StoredAsync(_title!);
        Assert.Equal(WikiAudience.Roles, stored.Audience);
    }

    // --- Search ---

    [Given(@"^a public page ""([^""]+)"" whose content contains ""([^""]+)""$")]
    public Task WithText(string title, string text) => wiki.CreateAsync(title, $"<p>{text}</p>");

    [Given(@"^a public page ""([^""]+)"" whose content contains only a paragraph ""([^""]+)""$")]
    public Task OnlyParagraph(string title, string text) => wiki.CreateAsync(title, $"<p>{text}</p>");

    [When(@"^""(\w+)"" searches for ""([^""]+)""$")]
    public async Task Searches(string userName, string term)
    {
        var viewer = await wiki.ReaderAsync(userName);
        _found = await wiki.WithAsync(s => s.SearchAsync(viewer, term));
    }

    [Then(@"^the result is ""([^""]+)""$")]
    public void Result(string title) => Assert.Equal([title], _found!.Select(p => p.Title));

    // --- Versions ---

    [Given(@"^the page ""([^""]+)"" with one version$")]
    public async Task OneVersion(string title)
    {
        await wiki.CreateAsync(title);
        _title = title;
        Assert.Single(await wiki.VersionsAsync(title));
    }

    [Given(@"^the page ""([^""]+)"" with two versions$")]
    public async Task TwoVersions(string title)
    {
        await wiki.CreateAsync(title, "<p>Wear goggles</p>");
        Assert.True((await wiki.ChangeAsync(title, p => p.Content = "<p>Rules changed</p>")).Succeeded);
        _title = title;
    }

    [When(@"^""(\w+)"" changes its content$")]
    public async Task ChangesContent(string userName) => _result = await wiki.ChangeAsync(_title!, p => p.Content = "<p>New rules</p>", userName);

    [When(@"^""(\w+)"" changes only its audience$")]
    public async Task ChangesAudience(string userName) =>
        _result = await wiki.ChangeAsync(_title!, p => p.Audience = WikiAudience.SignedIn, userName);

    [Then(@"^the page has two versions and the newest has the author ""(\w+)""$")]
    public async Task TwoVersionsBy(string userName)
    {
        Assert.True(_result!.Succeeded);
        var versions = await wiki.VersionsAsync(_title!);
        Assert.Equal(2, versions.Count);
        Assert.Equal(wiki.AuthorName(userName), versions[0].AuthorName);
        Assert.Equal("<p>New rules</p>", versions[0].Content);
    }

    [Then(@"^the page has one version$")]
    public async Task OneVersionLeft()
    {
        Assert.True(_result!.Succeeded);
        Assert.Single(await wiki.VersionsAsync(_title!));
        Assert.Equal(WikiAudience.SignedIn, (await wiki.StoredAsync(_title!)).Audience);
    }

    // --- Restore ---

    [Given(@"^the page ""([^""]+)"" whose first version contains ""([^""]+)"" and whose current content does not$")]
    public async Task FirstVersionContains(string title, string text)
    {
        await wiki.CreateAsync(title, $"<p>{text}</p>");
        Assert.True((await wiki.ChangeAsync(title, p => p.Content = "<p>Rules changed</p>")).Succeeded);
        _title = title;
    }

    [When(@"^""(\w+)"" restores the first version$")]
    public async Task Restores(string userName)
    {
        var actor = await wiki.ManagerAsync(userName);
        var address = await wiki.AddressAsync(_title!);
        _result = await wiki.WithAsync(s => s.RestoreAsync(actor, address, 1));
        Assert.True(_result.Succeeded, string.Join(", ", _result.Errors.Select(e => e.Code)));
    }

    [When(@"^an authorized user restores the first version$")]
    public Task AuthorizedRestores() => Restores("authorized");

    [Then(@"^the current content contains ""([^""]+)""$")]
    public async Task CurrentContains(string text) => Assert.Contains(text, (await wiki.StoredAsync(_title!)).Content);

    [Then(@"^the newest version has the author ""(\w+)""$")]
    public async Task NewestBy(string userName)
    {
        var versions = await wiki.VersionsAsync(_title!);
        Assert.Equal(3, versions.Count);
        Assert.Equal(wiki.AuthorName(userName), versions[0].AuthorName);
    }

    // --- Concurrent changes ---

    [Given(@"^""(\w+)"" and ""(\w+)"" open the page ""([^""]+)"" for editing$")]
    public async Task BothOpen(string first, string second, string title)
    {
        await wiki.CreateAsync(title);
        foreach (var userName in new[] { first, second })
        {
            await wiki.ManagerAsync(userName);
            _open[userName] = (await wiki.EditCopyAsync(title))!;
        }
    }

    [Given(@"^""(\w+)"" saves it$")]
    [When(@"^""(\w+)"" saves it$")]
    public async Task SavesIt(string userName)
    {
        var page = _open[userName];
        page.Content = $"<p>Changed by {userName}</p>";
        await SaveAsync(page, userName);
    }

    [Then(@"^the save is rejected with the message that the page was changed in the meantime$")]
    public void ChangedMeanwhile() => ExpectRejected(WikiIssueCode.ChangedMeanwhile, WikiFields.General);

    // --- Resources ---

    [Given(@"^the public page ""([^""]+)"" under the resource ""([^""]+)""$")]
    public Task UnderResource(string title, string resource) => wiki.CreateAsync(title, resource: resource);

    [When(@"^the resource ""([^""]+)"" is deleted$")]
    public async Task ResourceDeleted(string resource)
    {
        var admin = await driver.AdminAsync();
        Assert.True((await driver.WithAsync<Slotter.Bookables.ResourceService, Slotter.Bookables.ResourceResult>(s => s.DeleteAsync(admin, driver.Resource(resource)))).Succeeded);
    }

    [Then(@"^""([^""]+)"" is a top-level page$")]
    public async Task TopLevel(string title)
    {
        var page = await wiki.StoredAsync(title);
        Assert.Equal((null, null), (page.ParentId, page.ResourceId));
    }

    [Given(@"^the public page ""([^""]+)"" and the page ""([^""]+)"" for role ""(\w+)"", both under the resource ""([^""]+)""$")]
    public async Task LinkedPages(string publicPage, string restricted, string role, string resource)
    {
        await wiki.CreateAsync(publicPage, resource: resource);
        await wiki.CreateAsync(restricted, role: role, resource: resource);
    }

    [When(@"^""(\w+)"" without ""\w+"" asks for the pages of ""([^""]+)""$")]
    public async Task PagesOf(string userName, string resource)
    {
        var viewer = await wiki.ReaderAsync(userName);
        var view = await wiki.WithAsync(s => s.GetResourceViewAsync(viewer, driver.Resource(resource)));
        _offered = view.View!.Tree.SelectMany(Flatten).ToList();
    }

    private static IEnumerable<WikiPageLink> Flatten(WikiTreeNode node) =>
        (node.Page.Id > 0 ? [node.Page] : Enumerable.Empty<WikiPageLink>()).Concat(node.Children.SelectMany(Flatten));

    [Then(@"^only ""([^""]+)"" is offered$")]
    public void OnlyOffered(string title) => Assert.Equal([title], _offered!.Select(p => p.Title));

    // --- Export ---

    [Given(@"^a public page ""([^""]+)"" with address `([^`]+)` whose content contains a bold ""([^""]+)""$")]
    public Task WithBold(string title, string address, string text) => wiki.CreateAsync(title, $"<p><strong>{text}</strong> always.</p>", address: address);

    [When(@"^""(\w+)"" exports ""([^""]+)"" as Markdown$")]
    public async Task ExportsPage(string userName, string title)
    {
        var viewer = await wiki.ReaderAsync(userName);
        var address = await wiki.AddressAsync(title);
        _file = await driver.WithAsync<WikiExport, WikiFile?>(e => e.PageAsync(viewer, address));
    }

    [Then(@"^the file `([^`]+)` starts with ""([^""]+)"" and contains ""([^""]+)""$")]
    public void FileContent(string name, string start, string text)
    {
        Assert.Equal(name, _file!.Name);
        var markdown = Encoding.UTF8.GetString(_file.Content);
        Assert.StartsWith(start + "\n", markdown);
        Assert.Contains(text, markdown);
    }

    [Given(@"^the public page ""([^""]+)"" and the page ""([^""]+)"" for role ""(\w+)""$")]
    public async Task PublicAndRole(string publicPage, string restricted, string role)
    {
        await wiki.CreateAsync(publicPage);
        await wiki.CreateAsync(restricted, role: role);
    }

    [Given(@"^the public pages ""([^""]+)"" and ""([^""]+)"", ""([^""]+)"" links to `([^`]+)`$")]
    public async Task LinkingPages(string first, string second, string linking, string target)
    {
        foreach (var title in new[] { first, second })
        {
            await wiki.CreateAsync(title, title == linking ? $"<p>See <a href=\"{target}\">the instructions</a></p>" : "<p>Details follow.</p>");
        }
    }

    [When(@"^""(\w+)""(?: without ""\w+"")? exports the wiki$")]
    public async Task ExportsWiki(string userName)
    {
        var viewer = await wiki.ReaderAsync(userName);
        _file = await driver.WithAsync<WikiExport, WikiFile>(e => e.AllAsync(viewer));
    }

    private Dictionary<string, string> ZipEntries()
    {
        Assert.Equal("wiki.zip", _file!.Name);
        using var zip = new ZipArchive(new MemoryStream(_file.Content));
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var reader = new StreamReader(e.Open());
            return reader.ReadToEnd();
        });
    }

    [Then(@"^the ZIP file contains `([^`]+)` and `([^`]+)` and no file for ""([^""]+)""$")]
    public void ZipContains(string first, string second, string missing)
    {
        var entries = ZipEntries();
        Assert.Equal([first, second], entries.Keys.Order());
        Assert.DoesNotContain(entries.Values, v => v.Contains(missing));
    }

    [Then(@"^`([^`]+)` links to `([^`]+)`$")]
    public void FileLinks(string file, string target) => Assert.Contains($"]({target})", ZipEntries()[file]);

    // --- Delete ---

    [When(@"^a user deletes ""([^""]+)""$")]
    public async Task Deletes(string title)
    {
        var actor = await wiki.ManagerAsync();
        var id = await wiki.IdAsync(title);
        _result = await wiki.WithAsync(s => s.DeleteAsync(actor, id));
        _title = title;
    }

    [Then(@"^the deletion is rejected with the message that the page has (\d+) child pages?$")]
    public async Task HasChildren(int count)
    {
        Assert.False(_result!.Succeeded, "The page was deleted.");
        var issue = Assert.Single(_result.Errors);
        Assert.Equal((WikiIssueCode.HasChildren, count), (issue.Code, issue.Count));
        Assert.Contains($"has {count} child page", Issue(issue));
        await wiki.StoredAsync(_title!);
    }

    // --- Authors of deleted accounts ---

    [Given(@"^a version of ""([^""]+)"" by ""(\w+)""$")]
    public async Task VersionBy(string title, string userName)
    {
        await wiki.CreateAsync(title, author: userName);
        _title = title;
    }

    [When(@"^the account ""(\w+)"" is deleted$")]
    public async Task AccountDeleted(string userName)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, false))).Succeeded);
    }

    [Then(@"^the version shows the author ""deleted user""$")]
    public async Task DeletedAuthor()
    {
        var version = Assert.Single(await wiki.VersionsAsync(_title!));
        Assert.Null(version.AuthorName);
        Assert.Equal("deleted user",
            ServiceSteps.InEnglish(() => WikiText.Author(version.AuthorName, driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>())));
    }

    // --- Event log ---

    [When(@"^an authorized user creates the page ""([^""]+)""$")]
    public async Task AuthorizedCreates(string title) => await wiki.CreateAsync(title, author: "authorized");

    [Then(@"^the event log contains ""Wiki page (created|restored)"" with ""([^""]+)""$")]
    public async Task Logged(string type, string title)
    {
        var eventType = type == "created" ? EventTypes.Wiki.Created : EventTypes.Wiki.Restored;
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Wiki && e.Type == eventType);
        Assert.Equal(("authorized", title), (entry.ActorName, entry.SubjectName));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains($"{type} wiki page {title}") || e.Contains($"{type} an older version of wiki page {title}"));
    }
}
