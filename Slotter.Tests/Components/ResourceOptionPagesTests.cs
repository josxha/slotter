using Bunit;
using Microsoft.AspNetCore.Components;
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

        await FillAsync(page, "Internal name", "Finish");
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
        Assert.Contains("mud-input-error", Field(page, "Internal name").Closest(".mud-input-control")!.InnerHtml);
        Assert.Empty(await WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync()));
    }

    [Fact]
    public async Task Values_can_be_added_and_removed()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Internal name", "Finish");
        await FillAsync(page, "Value", "Gloss");

        await ClickAsync(page, "Add value");
        await FillAsync(page, "Value", "Matt");
        await page.InvokeAsync(() => page.FindAll("button[aria-label='Delete Gloss']")[0].ClickAsync(new()));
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

        await SwitchAsync(page, "Only for selected roles");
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

        Assert.Equal("Material (copy)", Field(page, "Internal name").GetAttribute("value"));
        await FillAsync(page, "Internal name", "Material (large)");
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
        Assert.Empty(page.FindAll("[role='combobox'][aria-label='Unit']"));
        await SwitchAsync(page, "Overrides price");
        Assert.Equal("per hour", page.Find("[role='combobox'][aria-label='Unit']").GetAttribute("value"));

        await FillAsync(page, "Internal name", "Booking type");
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

        await FillAsync(page, "Internal name", "Material");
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
        await FillAsync(page, "Internal name", "Booking type");
        await FillAsync(page, "Value", "Lending");
        await SwitchAsync(page, "Overrides slot length");
        await FillAsync(page, "Slot length", "24");
        await SwitchAsync(page, "Overrides end of booking");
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
        await FillAsync(page, "Internal name", "Booking type");
        await FillAsync(page, "Value", "Lending");
        await SwitchAsync(page, "Overrides slot length");
        await FillAsync(page, "Slot length", "25");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("mud-input-error", Field(page, "Slot length").Closest(".mud-input-control")!.InnerHtml));
        Assert.Null(await FindAsync("Booking type"));
    }

    /// <summary>Flips the switch labelled <paramref name="text"/> of the open value.</summary>
    private static Task SwitchAsync(IRenderedComponent<ResourceOptionEdit> page, string text)
    {
        var input = page.FindAll("label").Single(l => l.QuerySelector("input[type='checkbox']") is not null && l.TextContent.Trim() == text)
            .QuerySelector("input")!;
        return page.InvokeAsync(() => input.ChangeAsync(new ChangeEventArgs { Value = !input.HasAttribute("checked") }));
    }

    private static string[] Names(IRenderedComponent<ResourceOptionEdit> page) =>
        page.FindAll("[data-testid='value-name']").Select(e => e.TextContent.Trim()).ToArray();

    private static Task ClickInValueAsync(IRenderedComponent<ResourceOptionEdit> page, int value, string label) =>
        page.InvokeAsync(() => page.FindAll("[data-testid='option-value']")[value].QuerySelector($"button[aria-label='{label}']")!.ClickAsync(new()));

    private static Task OpenValueAsync(IRenderedComponent<ResourceOptionEdit> page, string name) =>
        page.InvokeAsync(() => page.FindAll("[data-testid='value-name']").Single(e => e.TextContent.Trim() == name).Closest("button")!.ClickAsync(new()));

    [Fact]
    public void New_value_shows_no_override_inputs()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");

        Assert.Equal(["Overrides price", "Only for selected roles", "Overrides slot length", "Overrides minimum duration", "Overrides end of booking"],
            page.FindAll("label").Where(l => l.QuerySelector("input[type='checkbox']") is not null).Select(l => l.TextContent.Trim()));
        Assert.Empty(page.FindAll("input[aria-label='Price'], input[aria-label='Roles']"));
        Assert.DoesNotContain(page.FindAll("label"), l => l.TextContent.Trim() is "Slot length" or "Minimum duration" or "End of booking");
    }

    [Fact]
    public async Task Turning_an_override_off_saves_the_default_and_keeps_the_input_while_open()
    {
        Assert.True((await SaveAsync(new ResourceOption
        {
            Name = "Booking type",
            Values = [new ResourceOptionValue { Name = "Lending", Price = 5m, PriceUnit = PriceUnit.Day, PriceMode = PriceMode.Replaces, SlotMinutes = 1440 }],
        })).Succeeded);
        var id = (await FindAsync("Booking type"))!.Id;
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        Assert.Equal("1", Field(page, "Slot length").GetAttribute("value"));

        await SwitchAsync(page, "Overrides slot length");
        Assert.DoesNotContain(page.FindAll("label"), l => l.TextContent.Trim() == "Slot length");
        await SwitchAsync(page, "Overrides slot length");
        Assert.Equal("1", Field(page, "Slot length").GetAttribute("value"));
        await SwitchAsync(page, "Overrides slot length");
        await SwitchAsync(page, "Overrides price");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var lending = Assert.Single((await FindAsync("Booking type"))!.Values);
        Assert.Equal((0m, PriceUnit.Hour, PriceMode.Adds, (int?)null), (lending.Price, lending.PriceUnit, lending.PriceMode, lending.SlotMinutes));
    }

    [Fact]
    public async Task Only_the_first_value_is_open_and_others_show_a_summary()
    {
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(new IdentityRole("Resin trained")));
        var roleId = (await WithAsync<RoleManager<IdentityRole>, IdentityRole?>(r => r.FindByNameAsync("Resin trained")))!.Id;
        Assert.True((await SaveAsync(new ResourceOption
        {
            Name = "Material",
            Values =
            [
                new ResourceOptionValue { Name = "PLA" },
                new ResourceOptionValue
                {
                    Name = "Resin", Price = 2m, SlotMinutes = 60, MinDurationMinutes = 120, EndRule = EndRule.EndMayExceed,
                    UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = roleId }],
                },
                new ResourceOptionValue { Name = "Lending", Price = 5m, PriceUnit = PriceUnit.Day, PriceMode = PriceMode.Replaces },
                new ResourceOptionValue { Name = "Member", Price = -0.5m },
            ],
        })).Succeeded);
        var id = (await FindAsync("Material"))!.Id;
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");

        Assert.Single(page.FindAll("label"), l => l.TextContent.Trim() == "Value");
        Assert.Equal("PLA", Field(page, "Value").GetAttribute("value"));
        var summaries = page.FindAll("[data-testid='value-summary']").Select(e => e.TextContent.Trim()).ToList();
        Assert.Equal(3, summaries.Count);
        Assert.Equal("+€2.00 / hour · slot length 1 hour · minimum 2 hours · End may exceed opening hours · only Resin trained", summaries[0]);
        Assert.Equal("€5.00 / day instead of the resource price", summaries[1]);
        Assert.Equal("(€0.50) / hour", summaries[2]);

        await OpenValueAsync(page, "Resin");
        Assert.Equal("Resin", Field(page, "Value").GetAttribute("value"));
        Assert.Contains("As the resource", page.FindAll("[data-testid='value-summary']").Select(e => e.TextContent.Trim()));
        Assert.Contains(page.FindAll("label"), l => l.TextContent.Trim() == "Roles");

        await OpenValueAsync(page, "Resin");
        Assert.DoesNotContain(page.FindAll("label"), l => l.TextContent.Trim() == "Value");
    }

    [Fact]
    public async Task Adding_a_value_opens_it_and_closes_the_open_one()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Value", "Gloss");

        await ClickAsync(page, "Add value");

        Assert.Equal(["Gloss", "New value"], Names(page));
        Assert.Equal("", Field(page, "Value").GetAttribute("value") ?? "");
        Assert.Equal("As the resource", page.Find("[data-testid='value-summary']").TextContent.Trim());
    }

    [Fact]
    public async Task Duplicate_inserts_a_copy_after_the_value_and_saves_it()
    {
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(new IdentityRole("Resin trained")));
        var roleId = (await WithAsync<RoleManager<IdentityRole>, IdentityRole?>(r => r.FindByNameAsync("Resin trained")))!.Id;
        Assert.True((await SaveAsync(new ResourceOption
        {
            Name = "Material",
            Values =
            [
                new ResourceOptionValue { Name = "Resin", Price = 2m, UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = roleId }] },
                new ResourceOptionValue { Name = "PLA" },
            ],
        })).Succeeded);
        var id = (await FindAsync("Material"))!.Id;
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");

        await ClickInValueAsync(page, 0, "Duplicate Resin");
        Assert.Equal(["Resin", "Resin (copy)", "PLA"], Names(page));
        Assert.Equal("Resin (copy)", Field(page, "Value").GetAttribute("value"));
        await FillAsync(page, "Value", "Resin (tough)");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var values = (await FindAsync("Material"))!.Values;
        Assert.Equal(["Resin", "Resin (tough)", "PLA"], values.Select(v => v.Name));
        Assert.All(values.Take(2), v => Assert.Equal((2m, false, roleId), (v.Price, v.UsableByAll, Assert.Single(v.Roles).RoleId)));
    }

    [Fact]
    public async Task Values_are_moved_and_saved_in_the_new_order()
    {
        Assert.True((await SaveAsync(new ResourceOption
        {
            Name = "Material",
            Values = [new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "PETG" }, new ResourceOptionValue { Name = "Resin" }],
        })).Succeeded);
        var id = (await FindAsync("Material"))!.Id;
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");

        await ClickInValueAsync(page, 2, "Move Resin up");
        Assert.Equal(["PLA", "Resin", "PETG"], Names(page));
        await ClickInValueAsync(page, 0, "Move PLA down");
        Assert.Equal(["Resin", "PLA", "PETG"], Names(page));
        var drop = page.FindComponent<MudBlazor.MudDropContainer<OptionValueRow>>();
        var petg = drop.Instance.Items.Single(r => r.Value.Name == "PETG");
        await page.InvokeAsync(() => drop.Instance.ItemDropped.InvokeAsync(new MudBlazor.MudItemDropInfo<OptionValueRow>(petg, "values", 0)));
        Assert.Equal(["PETG", "Resin", "PLA"], Names(page));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        Assert.Equal(["PETG", "Resin", "PLA"], (await FindAsync("Material"))!.Values.Select(v => v.Name));
        var list = RenderPage<ResourceOptionList>();
        list.WaitForAssertion(() => Assert.Matches("(?s)PETG.*Resin.*PLA", list.Find("tbody tr").TextContent));
    }

    [Fact]
    public async Task Rejected_save_opens_the_first_value_with_an_error_and_marks_it()
    {
        await MaterialAsync();
        var id = (await FindAsync("Material"))!.Id;
        var page = RenderPage<ResourceOptionEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        await OpenValueAsync(page, "Wood");
        await FillAsync(page, "Value", "acrylic");
        await OpenValueAsync(page, "Acrylic");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Equal("acrylic", Field(page, "Value").GetAttribute("value"));
        Assert.Single(page.FindAll("[data-testid='value-error']"));
        Assert.Contains("exists twice", page.Find(".mud-alert").TextContent);

        // A tap on a value ends as a drop at its own place; it changes nothing and keeps the errors.
        var drop = page.FindComponent<MudBlazor.MudDropContainer<OptionValueRow>>();
        var acrylic = drop.Instance.Items.Single(r => r.Value.Name == "Acrylic");
        await page.InvokeAsync(() => drop.Instance.ItemDropped.InvokeAsync(new MudBlazor.MudItemDropInfo<OptionValueRow>(acrylic, "values", 0)));
        Assert.Single(page.FindAll("[data-testid='value-error']"));
        Assert.Contains("exists twice", page.Find(".mud-alert").TextContent);
    }
}
