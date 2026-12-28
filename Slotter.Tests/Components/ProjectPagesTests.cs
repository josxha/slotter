using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Bunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Radzen.Blazor;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Projects;
using Slotter.Data;
using Slotter.Projects;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Components;

/// <summary>Project list, page, form and history (projects-ui).</summary>
public sealed class ProjectPagesTests : PageTestContext
{
    private ApplicationUser _jdoe = null!;
    private ApplicationUser _anna = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        // Radzen's services need bUnit's navigation manager, not the application's.
        Radzen.ServiceCollectionExtensions.AddRadzenComponents(Context.Services);
        // The first account becomes administrator.
        await App.CreateUserAsync("admin");
        _anna = await App.CreateUserAsync("anna", Permissions.CreateProjects);
        _jdoe = await SignInAsync("jdoe", Permissions.CreateProjects);
    }

    private async Task<int> CreateAsync(ApplicationUser by, string title, string content = "<p>Cut from 3 mm plywood</p>",
        ProjectVisibility visibility = ProjectVisibility.Public, int? originalId = null, params ProjectItem[] items)
    {
        var result = await WithAsync<ProjectService, ProjectResult>(s => s.SaveAsync(AccessControlFixture.Principal(by),
            new Project { Title = title, Content = content, Visibility = visibility, OriginalId = originalId, Items = items.ToList() }));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id;
    }

    private Task<Project> StoredAsync(int id) =>
        DbAsync(db => db.Projects.AsNoTracking().Include(p => p.Items).Include(p => p.Members).SingleAsync(p => p.Id == id));

    private IRenderedComponent<ProjectPage> RenderView(int id)
    {
        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".mud-progress-linear")));
        return page;
    }

    private static string[] Texts(IRenderedComponent<ProjectPage> page, string testId) =>
        page.FindAll($"[data-testid='{testId}']").Select(e => e.TextContent.Trim()).ToArray();

    [Fact]
    public async Task List_searches_marks_rebuilds_and_filters_own_projects()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box");
        Clock.Advance(TimeSpan.FromMinutes(5));
        await CreateAsync(_anna, "Laser-cut box v2", originalId: box);
        Clock.Advance(TimeSpan.FromMinutes(5));
        await CreateAsync(_anna, "Printed enclosure", "<p>PETG</p>");

        var page = RenderPage<ProjectList>();

        page.WaitForElement("[data-testid='project-list']");
        Assert.Equal(["Printed enclosure", "Laser-cut box v2", "Rebuild of Laser-cut box", "Laser-cut box"],
            page.FindAll("[data-testid='project-card'] a, [data-testid='project-card'] [data-testid='project-rebuild-of']").Select(e => e.TextContent.Trim()));
        Assert.NotNull(page.Find("[data-testid='project-new']"));

        await TypeAsync(page, "Search projects", "petg");
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='project-card']")));

        await TypeAsync(page, "Search projects", "");
        await ChooseAsync(page, "Only my projects");
        page.WaitForAssertion(() => Assert.Equal(["Laser-cut box"], page.FindAll("[data-testid='project-card'] a").Select(a => a.TextContent.Trim())));

        await ChooseAsync(page, "Only my projects");
        await page.InvokeAsync(() => page.FindComponent<MudBlazor.MudAutocomplete<BookingPerson>>().Instance.ValueChanged
            .InvokeAsync(new BookingPerson(_anna.Id, "anna", null)));
        page.WaitForAssertion(() => Assert.Equal(["Printed enclosure", "Laser-cut box v2"],
            page.FindAll("[data-testid='project-card'] a").Select(a => a.TextContent.Trim())));

        await TypeAsync(page, "Search projects", "nothing like this");
        page.WaitForElement("[data-testid='project-empty']");
    }

    [Fact]
    public async Task List_without_permission_offers_no_new_project()
    {
        await SignInAsync("ben");
        var page = RenderPage<ProjectList>();
        page.WaitForElement("[data-testid='project-empty']");
        Assert.Empty(page.FindAll("[data-testid='project-new']"));
    }

    [Fact]
    public async Task Page_shows_content_items_members_original_and_rebuilds()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box", "<p><strong>Sand</strong></p>",
            items: new ProjectItem { Name = "Plywood 3 mm", Description = "Birch", Count = 2, Url = "https://example.org/plywood" });
        var rebuild = await CreateAsync(_anna, "Laser-cut box v2", originalId: box);

        var page = RenderView(box);

        Assert.Equal("Laser-cut box", page.Find("[data-testid='project-title']").TextContent.Trim());
        Assert.Contains("<strong>Sand</strong>", page.Find("[data-testid='project-content']").InnerHtml);
        var item = page.Find("[data-testid='project-item']");
        Assert.Contains("Plywood 3 mm", item.TextContent);
        Assert.Contains("Birch", item.TextContent);
        Assert.Equal("https://example.org/plywood", item.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal(["jdoe"], Texts(page, "project-member"));
        Assert.Equal("Laser-cut box v2", page.Find("[data-testid='project-rebuilds'] a").TextContent.Trim());
        Assert.NotNull(page.Find("[data-testid='project-edit']"));
        // Members are changed only in the form.
        Assert.Empty(page.FindAll("[data-testid='project-add-member']"));

        var rebuildPage = RenderView(rebuild);
        Assert.Equal($"projects/{box}", rebuildPage.Find("[data-testid='project-original'] a").GetAttribute("href"));
        Assert.NotNull(rebuildPage.Find("[data-testid='project-items-empty']"));
    }

    [Fact]
    public async Task Non_members_get_no_change_actions_and_unknown_projects_are_not_found()
    {
        var box = await CreateAsync(_anna, "Laser-cut box");

        var page = RenderView(box);

        Assert.Empty(page.FindAll("[data-testid='project-edit']"));
        Assert.Empty(page.FindAll("[data-testid='project-delete']"));
        Assert.NotNull(page.Find("[data-testid='project-rebuild']"));
        Assert.NotNull(RenderView(9999).Find("[data-testid='project-not-found']"));
    }

    [Fact]
    public async Task Members_are_changed_in_the_form_and_saved_with_it()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box");
        var form = RenderPage<ProjectEdit>(p => p.Add(x => x.Id, box));
        form.WaitForElement("[data-testid='project-members-form']");

        await form.InvokeAsync(() => form.FindComponent<MudBlazor.MudAutocomplete<BookingPerson>>().Instance.ValueChanged
            .InvokeAsync(new BookingPerson(_anna.Id, "anna", null)));
        form.WaitForAssertion(() => Assert.Equal(2, form.FindAll("[data-testid='project-member']").Count));
        Assert.Single((await StoredAsync(box)).Members);
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.EndsWith($"/projects/{box}", Navigation.Uri));
        Assert.Equal(new[] { _anna.Id, _jdoe.Id }.Order(), (await StoredAsync(box)).Members.Select(m => m.UserId).Order());

        // Removing yourself asks before saving.
        form = RenderPage<ProjectEdit>(p => p.Add(x => x.Id, box));
        form.WaitForElement("[data-testid='project-members-form']");
        form.WaitForAssertion(() => Assert.Equal(2, form.FindAll("[data-testid='project-member']").Count));
        var own = form.FindComponents<MudBlazor.MudChip<string>>().Single(c => c.Instance.Value == _jdoe.Id);
        await form.InvokeAsync(() => own.Instance.OnClose.InvokeAsync(own.Instance));
        form.WaitForAssertion(() => Assert.Single(form.FindAll("[data-testid='project-member']")));
        var save = ClickAsync(form, "Save");
        await AnswerDialogAsync("Save");
        await save;
        await EventuallyAsync(async () => (await StoredAsync(box)).Members.Select(m => m.UserId).SequenceEqual([_anna.Id]));
        Assert.Equal([_anna.Id], (await StoredAsync(box)).Members.Select(m => m.UserId));
    }

    [Fact]
    public async Task New_project_keeps_its_creator_as_member()
    {
        var form = RenderPage<ProjectEdit>();
        form.WaitForElement("[data-testid='project-members-form']");
        var creator = Assert.Single(form.FindAll("[data-testid='project-member']"));
        Assert.Contains("jdoe", creator.TextContent);
        Assert.Null(creator.QuerySelector("button"));
    }

    [Fact]
    public async Task Delete_after_confirmation_removes_the_project()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box");
        var page = RenderView(box);

        var click = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await click;

        page.WaitForAssertion(() => Assert.EndsWith("/projects", Navigation.Uri));
        Assert.False(await DbAsync(db => db.Projects.AnyAsync()));
    }

    [Theory]
    [InlineData("en", "<h2>Steps</h2><ol>")]
    [InlineData("de", "<h2>Schritte</h2><ol>")]
    public void New_project_starts_with_a_template_in_the_users_language(string culture, string steps)
    {
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
        var page = RenderPage<ProjectEdit>();
        page.WaitForElement("[data-testid='project-title-field']");
        Assert.Contains(steps, page.FindComponent<RadzenHtmlEditor>().Instance.Value);
    }

    [Fact]
    public async Task Rebuild_starts_with_the_original_content_instead_of_the_template()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box");
        var page = RenderPage<ProjectEdit>(p => p.Add(x => x.RebuildOf, box));
        page.WaitForElement("[data-testid='project-title-field']");
        Assert.DoesNotContain("<h2>Steps</h2>", page.FindComponent<RadzenHtmlEditor>().Instance.Value);
    }

    [Fact]
    public async Task New_project_is_saved_with_items()
    {
        var page = RenderPage<ProjectEdit>();
        page.WaitForElement("[data-testid='project-title-field']");

        await TypeAsync(page, "Title", "Laser-cut box");
        await page.InvokeAsync(() => page.FindComponent<RadzenHtmlEditor>().Instance.ValueChanged.InvokeAsync("<p>Cut from 3 mm plywood</p>"));
        await ChooseAsync(page, "Public (also visitors who are not signed in)");
        await ClickAsync(page, "Add item");
        await ClickAsync(page, "Add item");
        await FillAsync(page, "Name", "Screws", 0);
        await FillAsync(page, "Name", "Plywood 3 mm", 1);
        await FillAsync(page, "Count", "2", 1);
        await FillAsync(page, "Web link", "https://example.org/plywood", 1);
        // Row 2 moves up; the button of row 1 is disabled.
        await page.InvokeAsync(() => page.FindAll("button[aria-label='Move up']")[1].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Matches(@"/projects/\d+$", Navigation.Uri));
        var id = await DbAsync(db => db.Projects.Select(p => p.Id).SingleAsync());
        var stored = await StoredAsync(id);
        Assert.Equal(("Laser-cut box", "<p>Cut from 3 mm plywood</p>", ProjectVisibility.Public), (stored.Title, stored.Content, stored.Visibility));
        Assert.Equal([("Plywood 3 mm", 2, 0), ("Screws", 1, 1)], stored.Items.OrderBy(i => i.Position).Select(i => (i.Name, i.Count, i.Position)));
        Assert.Equal(_jdoe.Id, Assert.Single(stored.Members).UserId);
    }

    [Fact]
    public async Task Errors_are_shown_at_the_fields_and_removing_an_item_clears_its_errors()
    {
        var page = RenderPage<ProjectEdit>();
        page.WaitForElement("[data-testid='project-title-field']");

        await ClickAsync(page, "Add item");
        await FillAsync(page, "Web link", "javascript:alert(1)");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Please correct the marked fields.", StatusMessages()));
        Assert.Contains("The title is required.", page.Markup);
        Assert.Contains("The name is required.", page.Markup);
        Assert.Contains("Enter a web address starting with http:// or https://.", page.Markup);

        await ClickAsync(page, "Remove item");
        Assert.DoesNotContain("The name is required.", page.Markup);
        Assert.False(await DbAsync(db => db.Projects.AnyAsync()));
    }

    [Fact]
    public async Task New_project_without_permission_is_not_offered()
    {
        await SignInAsync("ben");
        var page = RenderPage<ProjectEdit>();
        page.WaitForElement("[data-testid='project-not-found']");
    }

    [Fact]
    public async Task Edit_saves_changes_and_others_cannot_open_the_form()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood" });
        var page = RenderPage<ProjectEdit>(p => p.Add(x => x.Id, box));
        page.WaitForElement("[data-testid='project-title-field']");
        Assert.Equal("Laser-cut box", Field(page, "Title").GetAttribute("value"));

        await TypeAsync(page, "Title", "Box");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.EndsWith($"/projects/{box}", Navigation.Uri));
        Assert.Equal("Box", (await StoredAsync(box)).Title);
    }

    [Fact]
    public async Task Non_members_cannot_open_the_edit_form()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box");
        await ActAsAsync(_anna);
        var page = RenderPage<ProjectEdit>(p => p.Add(x => x.Id, box));
        page.WaitForElement("[data-testid='project-not-found']");
    }

    [Fact]
    public async Task Rebuild_form_starts_with_the_original()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood 3 mm", Count = 2 });
        await ActAsAsync(_anna);

        var page = RenderPage<ProjectEdit>(p => p.Add(x => x.RebuildOf, box));
        page.WaitForElement("[data-testid='project-rebuild-info']");
        Assert.Equal("Laser-cut box", Field(page, "Title").GetAttribute("value"));
        Assert.Equal("Plywood 3 mm", Field(page, "Name").GetAttribute("value"));
        Assert.Equal("<p>Cut from 3 mm plywood</p>", page.FindComponent<RadzenHtmlEditor>().Instance.Value);

        await TypeAsync(page, "Title", "Laser-cut box v2");
        await ClickAsync(page, "Save");

        await EventuallyAsync(() => DbAsync(db => db.Projects.AnyAsync(p => p.Title == "Laser-cut box v2" && p.OriginalId == box)));
    }

    [Fact]
    public async Task History_lists_versions_shows_one_and_restores()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box", items: new ProjectItem { Name = "Plywood" });
        var project = (await WithAsync<ProjectService, Project?>(s => s.GetForEditAsync(User, box)))!;
        project.Content = "<p>Second</p>";
        Assert.True((await WithAsync<ProjectService, ProjectResult>(s => s.SaveAsync(User, project))).Succeeded);

        var list = RenderPage<ProjectHistoryPage>(p => p.Add(x => x.Id, box));
        list.WaitForElement("[data-testid='project-history-list']");
        Assert.Equal(["jdoe", "jdoe"], list.FindAll("[data-testid='project-version-author']").Select(e => e.TextContent.Trim()));

        var version = RenderPage<ProjectHistoryPage>(p => p.Add(x => x.Id, box).Add(x => x.Number, 1));
        version.WaitForElement("[data-testid='project-version-content']");
        Assert.Contains("Cut from 3 mm plywood", version.Find("[data-testid='project-version-content']").TextContent);
        Assert.Contains("Plywood", version.Find("[data-testid='project-items']").TextContent);

        var click = ClickAsync(version, "Restore");
        await AnswerDialogAsync("Restore");
        await click;
        version.WaitForAssertion(() => Assert.EndsWith($"/projects/{box}", Navigation.Uri));
        Assert.Equal("<p>Cut from 3 mm plywood</p>", (await StoredAsync(box)).Content);
    }

    [Fact]
    public async Task History_of_a_project_without_members_shows_anonymous_and_no_restore_for_readers()
    {
        var box = await CreateAsync(_jdoe, "Laser-cut box");
        Assert.True((await WithAsync<ProjectService, ProjectResult>(s => s.RemoveMemberAsync(User, box, _jdoe.Id))).Succeeded);

        var list = RenderPage<ProjectHistoryPage>(p => p.Add(x => x.Id, box));
        list.WaitForElement("[data-testid='project-history-list']");
        Assert.Equal("anonymous", list.Find("[data-testid='project-version-author']").TextContent.Trim());
        Assert.DoesNotContain(list.FindAll("button"), b => b.TextContent.Trim() == "Restore");
        RenderPage<ProjectHistoryPage>(p => p.Add(x => x.Id, 9999)).WaitForElement("[data-testid='project-not-found']");
    }

    [Fact]
    public async Task Pages_are_German_in_German()
    {
        await CreateAsync(_jdoe, "Laser-cut box");
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("de");
        var page = RenderPage<ProjectList>();
        page.WaitForElement("[data-testid='project-list']");
        Assert.Contains("Neues Projekt", page.Markup);
        Assert.Contains("Nur meine Projekte", page.Markup);
    }
}

/// <summary>Project pages for a visitor who is not signed in (projects-ui).</summary>
public sealed class ProjectVisitorPageTests : PageTestContext
{
    [Fact]
    public async Task History_of_an_unreadable_project_asks_visitors_to_sign_in()
    {
        var jdoe = await App.CreateUserAsync("jdoe", [.. Permissions.All]);
        int id;
        using (var scope = App.Services.CreateScope())
        {
            var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(jdoe);
            var result = await scope.ServiceProvider.GetRequiredService<ProjectService>().SaveAsync(principal,
                new Project { Title = "Laser-cut box", Content = "<p>Text</p>", Visibility = ProjectVisibility.SignedIn });
            Assert.True(result.Succeeded);
            id = result.Id;
        }

        var page = RenderPage<ProjectHistoryPage>(p => p.Add(x => x.Id, id));

        page.WaitForAssertion(() => Assert.Contains("account/login?returnUrl=", Navigation.Uri));
    }
}
