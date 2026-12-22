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
            Values = [new ResourceOptionValue { Name = "Acrylic", Price = 2m }, new ResourceOptionValue { Name = "Wood", Price = 1m }],
        })).Succeeded);
        return (await WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync())).Single(o => o.Name == "Material").Id;
    }

    private Task<ResourceOption?> FindAsync(string name) => WithAsync<ResourceOptionService, ResourceOption?>(async s =>
        (await s.GetAllAsync()).SingleOrDefault(o => o.Name == name) is { } summary ? await s.GetAsync(summary.Id) : null);

    [Fact]
    public async Task New_option_is_saved_with_its_value()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        await FillAsync(page, "Name", "Finish");
        await FillAsync(page, "Value", "Matt");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var saved = await FindAsync("Finish");
        Assert.Equal("Matt", Assert.Single(saved!.Values).Name);
        Assert.Contains("Saved.", StatusMessages());
    }

    [Fact]
    public async Task Missing_name_is_marked_and_nothing_is_saved()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Contains("mud-input-error", Field(page, "Name").Closest(".mud-input-control")!.InnerHtml);
        Assert.Empty(await WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync()));
    }

    [Fact]
    public async Task Values_can_be_added_and_removed()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Name", "Finish");
        await FillAsync(page, "Value", "Gloss");

        await ClickAsync(page, "Add value");
        await FillAsync(page, "Value", "Matt", nth: 1);
        await page.InvokeAsync(() => page.FindAll("button[aria-label='Delete']")[0].ClickAsync(new()));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        Assert.Equal("Matt", Assert.Single((await FindAsync("Finish"))!.Values).Name);
    }

    [Fact]
    public async Task Restricting_a_value_to_a_role_is_saved()
    {
        var id = await MaterialAsync();
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(new IdentityRole("Resin trained")));
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");

        await ChooseAsync(page, "Holders of selected roles", nth: 0);
        page.WaitForElement("input[aria-label='Roles']");
        await SelectAsync(page, "Roles", "Resin trained");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var acrylic = Assert.Single((await FindAsync("Material"))!.Values, v => !v.UsableByAll);
        var role = await WithAsync<RoleManager<IdentityRole>, IdentityRole?>(r => r.FindByNameAsync("Resin trained"));
        Assert.Equal(role!.Id, Assert.Single(acrylic.Roles).RoleId);
    }

    [Fact]
    public async Task Copy_fills_the_form_and_saves_a_new_option()
    {
        var id = await MaterialAsync();
        Navigation.NavigateTo($"resource-options/new?copy={id}");
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        Assert.Equal("Material (copy)", Field(page, "Name").GetAttribute("value"));
        await FillAsync(page, "Name", "Material (large)");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        Assert.Equal(["Acrylic", "Wood"], (await FindAsync("Material (large)"))!.Values.Select(v => v.Name).Order());
        Assert.Equal(["Acrylic", "Wood"], (await FindAsync("Material"))!.Values.Select(v => v.Name).Order());
    }

    [Fact]
    public async Task Value_price_is_entered_with_its_unit_and_shown_in_the_list()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        Assert.Equal("per hour", page.Find("[role='combobox'][aria-label='Unit']").GetAttribute("value"));

        await FillAsync(page, "Name", "Booking type");
        await FillAsync(page, "Value", "Lending");
        await FillAsync(page, "Price", "5");
        await SelectAsync(page, "Unit", "per day", 0);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var lending = Assert.Single((await FindAsync("Booking type"))!.Values);
        Assert.Equal((5m, PriceUnit.Day), (lending.Price, lending.PriceUnit));

        var id = (await FindAsync("Booking type"))!.Id;
        var edit = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        edit.WaitForElement("input");
        Assert.Equal(("5.00", "per day"), (Field(edit, "Price").GetAttribute("value"),
            edit.Find("[role='combobox'][aria-label='Unit']").GetAttribute("value")));

        var list = RenderPage<ResourceOptionList>();
        list.WaitForAssertion(() => Assert.Contains("Lending: €5.00 / day", list.Find("tbody tr").TextContent));
    }

    [Fact]
    public async Task Duplicate_name_is_rejected()
    {
        await MaterialAsync();
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        await FillAsync(page, "Name", "Material");
        await FillAsync(page, "Value", "Any");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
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
        empty.WaitForAssertion(() => Assert.Contains("No options yet.", empty.Markup));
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

    [Fact]
    public async Task Value_booking_rules_are_saved_and_listed()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Name", "Booking type");
        await FillAsync(page, "Value", "Lending");
        await FillAsync(page, "Slot length", "24");
        await SelectAsync(page, "End of booking", "End in a later opening");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var lending = Assert.Single((await FindAsync("Booking type"))!.Values);
        Assert.Equal((1440, (int?)null, EndRule.EndInLaterOpening), (lending.SlotMinutes, lending.MinDurationMinutes, lending.EndRule));

        var list = RenderPage<ResourceOptionList>();
        list.WaitForAssertion(() => Assert.Contains(list.FindAll("[data-testid='value-rule']"), e => e.TextContent.Contains("slot length 1 day")));
    }

    [Fact]
    public async Task Invalid_value_slot_length_is_marked_at_the_field()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Name", "Booking type");
        await FillAsync(page, "Value", "Lending");
        await FillAsync(page, "Slot length", "25");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("mud-input-error", Field(page, "Slot length").Closest(".mud-input-control")!.InnerHtml));
        Assert.Null(await FindAsync("Booking type"));
    }
}
