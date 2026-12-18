using Bunit;
using Microsoft.AspNetCore.Identity;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

/// <summary>Option list and option form (resource-options, "Option pages" and "Copy an option").</summary>
public sealed class ResourceOptionPagesTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", Permissions.ManageResources);
    }

    private Task<ResourceResult> SaveAsync(ResourceOption option) => WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User, option));

    private async Task<int> MaterialAsync()
    {
        Assert.True((await SaveAsync(new ResourceOption
        {
            Name = "Material",
            Description = "Sheet material",
            Values = [new ResourceOptionValue { Name = "Acrylic", PricePerHour = 2m }, new ResourceOptionValue { Name = "Wood", PricePerHour = 1m }],
        })).Succeeded);
        return (await WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync())).Single(o => o.Name == "Material").Id;
    }

    private Task<ResourceOption?> FindAsync(string name) => WithAsync<ResourceOptionService, ResourceOption?>(async s =>
        (await s.GetAllAsync()).SingleOrDefault(o => o.Name == name) is { } summary ? await s.GetAsync(summary.Id) : null);

    private static Task ClickAsync(IRenderedComponent<ResourceOptionEdit> page, string text) =>
        page.InvokeAsync(() => page.FindAll("button").Single(b => b.TextContent.Trim() == text).ClickAsync(new()));

    [Fact]
    public async Task New_option_is_saved_with_its_value()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        page.FindAll("input")[0].Change("Finish");
        page.FindAll("input")[1].Change("Matt");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var saved = await FindAsync("Finish");
        Assert.Equal("Matt", Assert.Single(saved!.Values).Name);
        Assert.Contains("Saved.", Snackbars());
    }

    [Fact]
    public async Task Missing_name_is_marked_and_nothing_is_saved()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".mud-input-error")));
        Assert.Contains("Not saved. Correct the marked errors.", Snackbars());
        Assert.Empty(await WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync()));
    }

    [Fact]
    public async Task Values_can_be_added_and_removed()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        page.FindAll("input")[0].Change("Finish");

        await ClickAsync(page, "Add value");
        Assert.Equal(2, page.FindAll("button[aria-label='Delete']").Count);
        await page.FindAll("button[aria-label='Delete']")[0].ClickAsync(new());
        Assert.Single(page.FindAll("button[aria-label='Delete']"));
    }

    [Fact]
    public async Task Restricting_a_value_to_a_role_is_saved()
    {
        var id = await MaterialAsync();
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(new IdentityRole("Resin trained")));
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");

        // The second radio of the first value: usable by the selected roles only.
        await page.InvokeAsync(() => page.FindAll("input[type='radio']")[1].ClickAsync(new()));
        page.WaitForState(() => page.FindComponents<MudBlazor.MudSelect<string>>().Count == 1);
        var roles = page.FindComponent<MudBlazor.MudSelect<string>>();
        var role = await WithAsync<RoleManager<IdentityRole>, IdentityRole?>(r => r.FindByNameAsync("Resin trained"));
        await roles.InvokeAsync(() => roles.Instance.SelectOption(role!.Id));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var acrylic = Assert.Single((await FindAsync("Material"))!.Values, v => !v.UsableByAll);
        Assert.Equal(role.Id, Assert.Single(acrylic.Roles).RoleId);
    }

    [Fact]
    public async Task Copy_fills_the_form_and_saves_a_new_option()
    {
        var id = await MaterialAsync();
        Navigation.NavigateTo($"resource-options/new?copy={id}");
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        Assert.Equal("Material (copy)", page.FindAll("input")[0].GetAttribute("value"));
        page.FindAll("input")[0].Change("Material (large)");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        Assert.Equal(["Acrylic", "Wood"], (await FindAsync("Material (large)"))!.Values.Select(v => v.Name).Order());
        Assert.Equal(["Acrylic", "Wood"], (await FindAsync("Material"))!.Values.Select(v => v.Name).Order());
    }

    [Fact]
    public async Task Duplicate_name_is_rejected()
    {
        await MaterialAsync();
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        page.FindAll("input")[0].Change("Material");
        page.FindAll("input")[1].Change("Any");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", Snackbars()));
        Assert.EndsWith("/", Navigation.Uri);
    }

    [Fact]
    public void Unknown_option_shows_not_found()
    {
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Option not found.", page.Markup));
    }

    [Fact]
    public async Task List_shows_options_and_deletes_after_confirmation()
    {
        var empty = RenderPage<ResourceOptionList>();
        empty.WaitForAssertion(() => Assert.Contains("mud-typography", empty.Markup));
        Assert.Empty(empty.FindAll("table"));

        await MaterialAsync();
        var page = RenderPage<ResourceOptionList>();
        page.WaitForAssertion(() => Assert.Contains("Material", Assert.Single(page.FindAll("tbody tr")).TextContent));
        Assert.Contains("Acrylic", page.Find("tbody tr").TextContent);

        // The click finishes only after the message box is answered.
        var delete = page.InvokeAsync(() => page.Find("button[aria-label='Delete']").ClickAsync(new()));
        var dialog = Dialogs!;
        dialog.WaitForAssertion(() => Assert.NotEmpty(dialog.FindAll("button")));
        await dialog.InvokeAsync(() => dialog.FindAll("button").Single(b => b.TextContent.Trim() == "Delete").ClickAsync(new()));
        await delete;

        page.WaitForAssertion(() => Assert.Empty(page.FindAll("tbody tr")));
        Assert.Null(await FindAsync("Material"));
    }
}
