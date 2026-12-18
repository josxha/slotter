using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

/// <summary>The resource form (resource-management-ui).</summary>
public sealed class ResourceEditPageTests : PageTestContext
{
    private int _existing;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        _existing = await ResourceAsync("Laser cutter");
        Assert.True((await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "Printers" }))).Succeeded);
        Assert.True((await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User, new ResourceOption
        {
            Name = "Material",
            Values = [new ResourceOptionValue { Name = "Acrylic", PricePerHour = 2m }],
        }))).Succeeded);
    }

    private IRenderedComponent<ResourceEdit> Render(int? id = null)
    {
        var page = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    private Task<Resource> LoadAsync(string name) => DbAsync(db => db.Resources.Include(r => r.RoleSchedules).Include(r => r.Options)
        .Include(r => r.Roles).Include(r => r.Group).SingleAsync(r => r.Name == name));

    private static Task ClickRadioAsync(IRenderedComponent<ResourceEdit> page, string text) =>
        page.InvokeAsync(() => page.FindAll("label").First(l => l.TextContent.Trim() == text).QuerySelector("input")!.ClickAsync(new()));

    [Fact]
    public async Task New_resource_with_group_role_schedule_option_and_access_roles_is_saved()
    {
        var page = Render();
        await FillAsync(page, "Name", "3D printer");
        await SelectAsync(page, "Group", "Printers");
        await ClickAsync(page, "Add");
        await SelectAsync(page, "Role", "admin-role");
        await SelectAsync(page, "Opening hours", "Lab");
        await ClickAsync(page, "Add option");
        await SelectAsync(page, "Option", "Material");
        await ClickRadioAsync(page, "Holders of selected roles");
        await SelectAsync(page, "Roles", "admin-role");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var saved = await LoadAsync("3D printer");
        Assert.Equal("Printers", saved.Group!.Name);
        Assert.Single(saved.RoleSchedules);
        Assert.Single(saved.Options);
        Assert.False(saved.BookableByAll);
        Assert.Single(saved.Roles);
    }

    [Fact]
    public async Task Errors_are_shown_and_removed_rows_drop_theirs()
    {
        var page = Render();
        await ClickAsync(page, "Add");
        await ClickAsync(page, "Add option");
        await ClickAsync(page, "Save");

        Assert.Contains("Not saved. Correct the marked errors.", Snackbars());
        page.WaitForAssertion(() => Assert.True(page.FindAll(".mud-alert").Count >= 2));
        var alerts = page.FindAll(".mud-alert").Count;
        await page.InvokeAsync(() => page.FindAll("button[aria-label='Delete']")[1].ClickAsync(new()));
        await page.InvokeAsync(() => page.FindAll("button[aria-label='Delete']")[0].ClickAsync(new()));

        page.WaitForAssertion(() => Assert.True(page.FindAll(".mud-alert").Count < alerts));
        Assert.Empty(page.FindAll("button[aria-label='Delete']"));
        Assert.Equal(1, await DbAsync(db => db.Resources.CountAsync()));
    }

    [Fact]
    public async Task Existing_resource_is_changed_and_copied()
    {
        var page = Render(_existing);
        Assert.Equal("Laser cutter", Field(page, "Name").GetAttribute("value"));
        await FillAsync(page, "Name", "Laser cutter 2");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        Assert.Equal(_existing, (await LoadAsync("Laser cutter 2")).Id);

        Navigation.NavigateTo($"resources/new?copy={_existing}");
        var copy = Render();
        Assert.Equal("Laser cutter 2 (copy)", Field(copy, "Name").GetAttribute("value"));
    }

    [Fact]
    public void Unknown_resource_is_not_found() =>
        Assert.Contains("Resource not found.", RenderPage<ResourceEdit>(p => p.Add(x => x.Id, 999)).WaitForElement(".mud-alert").TextContent);
}
