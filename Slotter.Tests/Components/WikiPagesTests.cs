using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Bunit;
using Microsoft.EntityFrameworkCore;
using Radzen.Blazor;
using Slotter.Authorization;
using Slotter.Components.Pages.Wiki;
using Slotter.Data;
using Slotter.Wiki;

namespace Slotter.Tests.Components;

/// <summary>Wiki list, page, edit and history pages (wiki-ui).</summary>
public sealed class WikiPagesTests : PageTestContext
{
    private ApplicationUser _admin = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        // Radzen's services need bUnit's navigation manager, not the application's.
        Radzen.ServiceCollectionExtensions.AddRadzenComponents(Context.Services);
        _admin = await SignInAsync("admin", [.. Permissions.All]);
    }

    /// <summary>Creates a page and returns its ID.</summary>
    private Task<int> CreateAsync(string title, string content = "<p>Text</p>", int? parentId = null,
        WikiAudience audience = WikiAudience.Public) =>
        WithAsync<WikiService, int>(async s =>
        {
            var page = new WikiPage { Title = title, Content = content, ParentId = parentId, Audience = audience };
            var result = await s.SaveAsync(User, page);
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
            return await DbAsync(db => db.WikiPages.Where(p => p.Address == result.Address).Select(p => p.Id).SingleAsync());
        });

    private Task<List<WikiPage>> StoredAsync() => DbAsync(db => db.WikiPages.AsNoTracking().OrderBy(p => p.Id).ToListAsync());

    private IRenderedComponent<WikiPageDisplay> RenderView(string address)
    {
        var page = RenderPage<WikiPageDisplay>(p => p.Add(x => x.Address, address));
        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".mud-progress-linear")));
        return page;
    }

    private static string[] Links(IRenderedComponent<WikiIndex> page, string testId) =>
        page.FindAll($"[data-testid='{testId}'] a").Select(i => i.TextContent.Trim()).ToArray();

    [Fact]
    public async Task List_shows_sections_and_search_results()
    {
        var machines = await CreateAsync("Machines", "<p>Our machines</p>");
        await CreateAsync("Laser cutter", "<p>Wear goggles</p>", machines);
        for (var i = 1; i <= 6; i++)
        {
            await CreateAsync($"Machine {i}", parentId: machines);
        }

        await CreateAsync("Area rules", "<p>Shoes</p>");

        var page = RenderPage<WikiIndex>();

        page.WaitForElement("[data-testid='wiki-sections']");
        var sections = page.FindAll("[data-testid='wiki-section']");
        Assert.Equal(["Area rules", "Shoes"], sections[0].QuerySelectorAll("a, p").Select(e => e.TextContent.Trim()));
        Assert.Contains("Our machines", sections[1].TextContent);
        Assert.Equal(["Machines", "Laser cutter", "Machine 1", "Machine 2", "Machine 3", "Machine 4", "2 more"],
            sections[1].QuerySelectorAll("a").Select(a => a.TextContent.Trim()));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "wiki/new");
        Assert.Equal("wiki/export.zip", page.Find("[data-testid='wiki-export']").GetAttribute("href"));

        await TypeAsync(page, "Search", "goggles");
        page.WaitForAssertion(() => Assert.Equal(["Laser cutter"], Links(page, "wiki-results")));
        await TypeAsync(page, "Search", "nothing like this");
        page.WaitForAssertion(() => Assert.Equal("No page found.", page.Find("[data-testid='wiki-results']").TextContent.Trim()));
    }

    [Fact]
    public async Task List_without_pages_and_permission_offers_nothing_to_create()
    {
        await SignInAsync("jdoe");

        var page = RenderPage<WikiIndex>();

        page.WaitForAssertion(() => Assert.Contains("There are no pages yet.", page.Markup));
        Assert.DoesNotContain(page.FindAll("a"), a => a.GetAttribute("href") == "wiki/new");
    }

    [Fact]
    public async Task Page_shows_content_parents_tree_and_actions()
    {
        var machines = await CreateAsync("Machines");
        await CreateAsync("Laser cutter", "<p><strong>Wear goggles</strong></p><script>alert(1)</script>", machines);
        var laser = (await StoredAsync()).Single(p => p.Title == "Laser cutter");
        await CreateAsync("Lenses", parentId: laser.Id);

        var page = RenderView("laser-cutter");

        Assert.Contains("<strong>Wear goggles</strong>", page.Find("[data-testid='wiki-content']").InnerHtml);
        Assert.DoesNotContain("script", page.Find("[data-testid='wiki-content']").InnerHtml);
        Assert.Contains("Machines", page.Find("[data-testid='wiki-parents']").TextContent);
        var tree = page.Find("[data-testid='wiki-page-tree']");
        Assert.Equal(["Machines", "Laser cutter", "Lenses"], tree.QuerySelectorAll("a").Select(a => a.TextContent.Trim()));
        Assert.Equal("page", tree.QuerySelector("a[href='wiki/laser-cutter']")!.GetAttribute("aria-current"));
        Assert.Single(tree.QuerySelectorAll("[aria-current]"));
        Assert.StartsWith("Last changed on ", page.Find("[data-testid='wiki-updated']").TextContent.Trim());
        Assert.Equal("wiki/laser-cutter/export.md", page.Find("[data-testid='wiki-download']").GetAttribute("href"));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "wiki/laser-cutter/edit");
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "wiki/laser-cutter/history");

        await ClickAsync(page, "Print");
        Assert.Contains(Context.JSInterop.Invocations, i => i.Identifier == "print");
    }

    [Fact]
    public async Task Readers_without_permission_get_no_actions()
    {
        await CreateAsync("Laser cutter");
        await SignInAsync("jdoe");

        var page = RenderView("laser-cutter");

        Assert.DoesNotContain(page.FindAll("a"), a => a.GetAttribute("href") == "wiki/laser-cutter/edit");
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "Delete");
        Assert.NotNull(page.Find("[data-testid='wiki-download']"));
    }

    [Fact]
    public async Task Unknown_page_is_not_found()
    {
        await CreateAsync("Members", audience: WikiAudience.SignedIn);

        Assert.NotNull(RenderView("unknown").Find("[data-testid='wiki-not-found']"));
        Assert.Empty(RenderView("members").FindAll("[data-testid='wiki-not-found']"));
    }

    [Fact]
    public async Task Delete_after_confirmation_removes_the_page()
    {
        await CreateAsync("Laser cutter");
        var page = RenderView("laser-cutter");

        var click = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await click;

        page.WaitForAssertion(() => Assert.EndsWith("/wiki", Navigation.Uri));
        Assert.Empty(await StoredAsync());
        Assert.Contains("Page \"Laser cutter\" deleted.", StatusMessages());
    }

    [Fact]
    public async Task Delete_of_a_page_with_children_is_rejected()
    {
        var machines = await CreateAsync("Machines");
        await CreateAsync("Laser cutter", parentId: machines);
        var page = RenderView("machines");

        var click = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await click;

        page.WaitForAssertion(() => Assert.Contains("The page has 1 child page. Move or delete it first.", StatusMessages()));
        Assert.Equal(2, (await StoredAsync()).Count);
    }

    [Fact]
    public async Task New_page_takes_the_address_from_the_title_and_saves()
    {
        var page = RenderPage<WikiEdit>();
        page.WaitForElement("[data-testid='wiki-title']");

        await TypeAsync(page, "Title", "Löt-Station");
        Assert.Equal("loet-station", Field(page, "Address").GetAttribute("value"));
        await page.InvokeAsync(() => page.FindComponent<RadzenHtmlEditor>().Instance.ValueChanged.InvokeAsync("<p>Hot</p>"));
        await ChooseAsync(page, "All signed-in users");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/wiki/loet-station", Navigation.Uri));
        var stored = Assert.Single(await StoredAsync());
        Assert.Equal(("Löt-Station", "loet-station", "<p>Hot</p>", WikiAudience.SignedIn), (stored.Title, stored.Address, stored.Content, stored.Audience));
        Assert.Contains("Page saved.", StatusMessages());
    }

    [Fact]
    public async Task Errors_are_shown_at_the_fields()
    {
        await CreateAsync("Laser cutter");
        var page = RenderPage<WikiEdit>();
        page.WaitForElement("[data-testid='wiki-title']");

        await TypeAsync(page, "Title", "Laser cutter");
        await TypeAsync(page, "Address", "New");
        await ChooseAsync(page, "Selected roles");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Please correct the marked fields.", StatusMessages()));
        Assert.Contains("The title is already in use.", page.Markup);
        Assert.Contains("Choose at least one role.", page.Markup);
        Assert.Contains("are not allowed", page.Markup);
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Edit_changes_the_address_only_when_entered_and_offers_the_parent_from_the_query()
    {
        var machines = await CreateAsync("Machines");
        await CreateAsync("Laser cutter", parentId: machines);

        var edit = RenderPage<WikiEdit>(p => p.Add(x => x.Address, "laser-cutter"));
        edit.WaitForElement("[data-testid='wiki-title']");
        await TypeAsync(edit, "Title", "Laser");
        Assert.Equal("laser-cutter", Field(edit, "Address").GetAttribute("value"));
        await ClickAsync(edit, "Save");
        edit.WaitForAssertion(() => Assert.EndsWith("/wiki/laser-cutter", Navigation.Uri));
        Assert.Contains(await StoredAsync(), p => p.Title == "Laser" && p.Address == "laser-cutter");

        var rename = RenderPage<WikiEdit>(p => p.Add(x => x.Address, "laser-cutter"));
        rename.WaitForElement("[data-testid='wiki-address']");
        await TypeAsync(rename, "Address", "trotec");
        await ClickAsync(rename, "Save");
        rename.WaitForAssertion(() => Assert.EndsWith("/wiki/trotec", Navigation.Uri));
        Assert.Contains(await StoredAsync(), p => p.Title == "Laser" && p.Address == "trotec");

        var unknown = RenderPage<WikiEdit>(p => p.Add(x => x.Address, "unknown"));
        unknown.WaitForAssertion(() => Assert.Contains("Page not found.", unknown.Markup));

        Navigation.NavigateTo($"wiki/new?parent={machines}");
        var child = RenderPage<WikiEdit>();
        child.WaitForElement("[data-testid='wiki-title']");
        Assert.Equal($"page-{machines}", child.FindComponent<MudBlazor.MudSelect<string>>().Instance.Value);
    }

    [Fact]
    public async Task New_page_for_a_resource_is_saved_under_it()
    {
        var laser = await ResourceAsync("Laser cutter");

        Navigation.NavigateTo($"wiki/new?resource={laser}");
        var page = RenderPage<WikiEdit>();
        page.WaitForElement("[data-testid='wiki-title']");
        var parent = page.FindComponent<MudBlazor.MudSelect<string>>().Instance;
        page.WaitForAssertion(() => Assert.Equal(($"resource-{laser}", "Laser cutter (resource)"), (parent.Value, parent.ToStringFunc!(parent.Value))));
        await TypeAsync(page, "Title", "Laser cutter safety");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/wiki/laser-cutter-safety", Navigation.Uri));
        Assert.Equal(laser, (await StoredAsync()).Single().ResourceId);
    }

    [Fact]
    public async Task Resource_overview_shows_rules_and_its_pages()
    {
        var laser = await ResourceAsync("Laser cutter");
        await WithAsync<WikiService, WikiResult>(s => s.SaveAsync(User, new WikiPage { Title = "Laser cutter safety", ResourceId = laser, Audience = WikiAudience.Public }));
        await CreateAsync("Area rules");

        var overview = RenderPage<WikiResourcePage>(p => p.Add(x => x.Id, laser));
        overview.WaitForElement("[data-testid='wiki-resource-rules']");
        Assert.Contains("Slot length", overview.Find("[data-testid='wiki-resource-rules']").TextContent);
        var tree = overview.Find("[data-testid='wiki-page-tree']");
        Assert.Equal(["Laser cutter", "Laser cutter safety"], tree.QuerySelectorAll("a").Select(a => a.TextContent.Trim()));
        Assert.Equal("page", tree.QuerySelector($"a[href='wiki/resources/{laser}']")!.GetAttribute("aria-current"));
        Assert.Contains(overview.FindAll("a"), a => a.GetAttribute("href") == $"wiki/new?resource={laser}");

        var index = RenderPage<WikiIndex>();
        index.WaitForElement("[data-testid='wiki-sections']");
        Assert.Equal(["Area rules", "Resources"], index.FindAll("[data-testid='wiki-section'] h6, [data-testid='wiki-section'] .mud-typography-h6")
            .Select(e => e.TextContent.Trim()).Distinct());

        var unknown = RenderPage<WikiResourcePage>(p => p.Add(x => x.Id, laser + 100));
        unknown.WaitForElement("[data-testid='wiki-not-found']");
    }

    [Fact]
    public async Task History_lists_versions_and_restores_one()
    {
        await CreateAsync("Laser cutter", "<p>Old</p>");
        await WithAsync<WikiService, WikiResult>(async s =>
        {
            var page = (await s.GetForEditAsync("laser-cutter"))!;
            page.Content = "<p>New</p>";
            return await s.SaveAsync(User, page);
        });

        var history = RenderPage<WikiHistory>(p => p.Add(x => x.Address, "laser-cutter"));
        history.WaitForElement("[data-testid='wiki-history']");
        Assert.Equal(2, history.FindAll("[data-testid='wiki-history'] tbody tr").Count);
        Assert.Contains("admin", history.Find("[data-testid='wiki-history']").TextContent);

        var version = RenderPage<WikiHistory>(p => p.Add(x => x.Address, "laser-cutter").Add(x => x.Number, 1));
        version.WaitForElement("[data-testid='wiki-version-content']");
        Assert.Contains("Old", version.Find("[data-testid='wiki-version-content']").TextContent);

        var click = ClickAsync(version, "Restore");
        await AnswerDialogAsync("Restore");
        await click;

        version.WaitForAssertion(() => Assert.EndsWith("/wiki/laser-cutter", Navigation.Uri));
        Assert.Equal("<p>Old</p>", (await StoredAsync()).Single().Content);
        Assert.Contains("Version 1 restored.", StatusMessages());

        var missing = RenderPage<WikiHistory>(p => p.Add(x => x.Address, "laser-cutter").Add(x => x.Number, 9));
        missing.WaitForAssertion(() => Assert.Contains("Version not found.", missing.Markup));
    }
}

/// <summary>Wiki page for a visitor who is not signed in (wiki-ui).</summary>
public sealed class WikiVisitorPageTests : PageTestContext
{
    [Fact]
    public async Task Unreadable_page_asks_visitors_to_sign_in()
    {
        var admin = await App.CreateUserAsync("admin", [.. Permissions.All]);
        using (var scope = App.Services.CreateScope())
        {
            var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(admin);
            var result = await scope.ServiceProvider.GetRequiredService<WikiService>().SaveAsync(principal,
                new WikiPage { Title = "Members", Content = "<p>Text</p>", Audience = WikiAudience.SignedIn });
            Assert.True(result.Succeeded);
        }

        var page = RenderPage<WikiPageDisplay>(p => p.Add(x => x.Address, "members"));

        page.WaitForAssertion(() => Assert.Contains("account/login?returnUrl=", Navigation.Uri));
    }
}
