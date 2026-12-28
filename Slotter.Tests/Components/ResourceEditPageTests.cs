using System.Globalization;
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
    private int _printers;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        // In group "General"; sets price, slot length, opening hours and access itself.
        _existing = await ResourceAsync("Laser cutter");
        _printers = (await SaveGroupAsync(new ResourceGroup { Name = "Printers", Defaults = { Price = 3m, BookableByAll = true } })).Id!.Value;
        Assert.True((await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User, new ResourceOption
        {
            Name = "Material",
            Values = [new ResourceOptionValue { Name = "Acrylic", Price = 2m }],
        }))).Succeeded);
    }

    private IRenderedComponent<ResourceEdit> Render(int? id = null)
    {
        var page = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    private Task<Resource> LoadAsync(string name) => DbAsync(db => db.Resources.Include(r => r.Options).SingleAsync(r => r.Name == name));

    private static List<string> GroupValues(IRenderedComponent<ResourceEdit> page) =>
        [.. page.FindAll("[data-testid='group-value']").Select(e => e.TextContent.Trim())];

    /// <summary>A new resource in "Printers" with name "3D printer".</summary>
    private async Task<IRenderedComponent<ResourceEdit>> NewPrinterAsync()
    {
        var page = Render();
        await FillAsync(page, "Name", "3D printer");
        await SelectAsync(page, "Group", "Printers");
        page.WaitForAssertion(() => Assert.NotEmpty(GroupValues(page)));
        return page;
    }

    [Fact]
    public async Task New_resource_shows_the_group_values_and_saves_only_its_overrides()
    {
        var page = Render();
        Assert.Contains("Select a group to see its settings.", page.Markup);
        await FillAsync(page, "Name", "3D printer");
        await SelectAsync(page, "Group", "Printers");

        page.WaitForAssertion(() => Assert.Contains("Price: €3.00 / hour (from the group)", GroupValues(page)));
        Assert.Contains("Default opening hours: Lab (from the group)", GroupValues(page));
        Assert.Contains("Booking access: All users (from the group)", GroupValues(page));
        await ChooseAsync(page, "Overrides opening hours");
        await ClickAsync(page, "Add");
        await SelectAsync(page, "Role", "admin-role");
        await SelectAsync(page, "Opening hours", "Lab");
        await ClickAsync(page, "Add option");
        await SelectAsync(page, "Option", "Material");
        // Last: the multi-select stays open.
        await ChooseAsync(page, "Overrides booking access");
        await ChooseAsync(page, "Holders of selected roles");
        await SelectAsync(page, "Roles", "admin-role");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var saved = await LoadAsync("3D printer");
        Assert.Equal((_printers, ResourceOverrides.Access | ResourceOverrides.OpeningHours), (saved.GroupId, saved.Overrides));
        Assert.Equal((3m, false, await LabAsync()), (saved.Price, saved.BookableByAll, saved.DefaultScheduleId));
        Assert.Single(saved.OwnAccessRoles);
        Assert.Single(saved.OwnRoleSchedules);
        Assert.Single(saved.Options);
    }

    [Fact]
    public async Task Group_is_required()
    {
        var page = Render();
        await FillAsync(page, "Name", "3D printer");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Select a group.", page.Markup));
        Assert.Equal(0, await DbAsync(db => db.Resources.CountAsync(r => r.Name == "3D printer")));
    }

    [Fact]
    public async Task Turning_an_override_off_takes_the_group_value_again()
    {
        var page = Render(_existing);
        await ChooseAsync(page, "Overrides price");
        page.WaitForAssertion(() => Assert.Contains("Price: €0.00 / hour (from the group)", GroupValues(page)));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var saved = await LoadAsync("Laser cutter");
        Assert.False(saved.Overrides.HasFlag(ResourceOverrides.Price));
        Assert.Equal((0m, 0m), (saved.Price, saved.Own.Price));
    }

    [Fact]
    public async Task Errors_are_shown_and_removed_rows_drop_theirs()
    {
        var page = await NewPrinterAsync();
        await FillAsync(page, "Name", "");
        await ChooseAsync(page, "Overrides opening hours");
        await ClickAsync(page, "Add");
        await ClickAsync(page, "Add option");
        await ClickAsync(page, "Save");

        Assert.Contains("Not saved. Correct the marked errors.", StatusMessages());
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
    public async Task Durations_are_entered_with_a_unit_and_saved_in_minutes()
    {
        await DbAsync(db => db.Resources.Where(r => r.Id == _existing).ExecuteUpdateAsync(u => u
            .SetProperty(r => r.Own.CancellationDeadlineMinutes, 1440).SetProperty(r => r.Own.BufferAfterMinutes, 60)
            .SetProperty(r => r.Overrides, r => r.Overrides | ResourceOverrides.CancellationDeadline | ResourceOverrides.Buffers)));
        var page = Render(_existing);
        await ChooseAsync(page, "Overrides minimum duration");
        Assert.Equal("1", Field(page, "Cancellation deadline").GetAttribute("value"));
        // The empty minimum duration starts in the unit of the slot length (30 minutes).
        Assert.Equal(["minutes", "minutes", "days", "minutes", "hours"], UnitTexts(page));

        // Slot length 2 hours, minimum duration 1 day, buffer before 120 minutes; the buffer after keeps its unit hours.
        await FillAsync(page, "Slot length", "2");
        await SelectAsync(page, "Unit", "hours", 1);
        await FillAsync(page, "Minimum duration", "1");
        await SelectAsync(page, "Unit", "days", 2);
        await FillAsync(page, "Buffer before", "120");
        await FillAsync(page, "Buffer after", "2");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var saved = await LoadAsync("Laser cutter");
        Assert.Equal((120, 1440, 120, 120, 1440),
            (saved.SlotMinutes, saved.MinDurationMinutes, saved.BufferBeforeMinutes, saved.BufferAfterMinutes, saved.CancellationDeadlineMinutes));
    }

    [Fact]
    public async Task Slot_length_of_one_day_is_saved()
    {
        var page = Render(_existing);
        var slotUnit = page.Find(".duration-field [role='combobox'][aria-label='Unit']");
        await page.InvokeAsync(() => slotUnit.Closest(".mud-input-control")!.MouseDownAsync(new()));
        var popovers = Popovers!;
        popovers.WaitForAssertion(() => Assert.Equal(["minutes", "hours", "days"], popovers.FindAll(".mud-list-item").Select(i => i.TextContent.Trim())));
        await page.InvokeAsync(() => popovers.FindAll(".mud-list-item").Single(i => i.TextContent.Trim() == "days").ClickAsync(new()));
        await FillAsync(page, "Slot length", "1");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        Assert.Equal(1440, (await LoadAsync("Laser cutter")).SlotMinutes);
    }

    [Fact]
    public async Task Cleared_fields_are_validated()
    {
        var page = Render(_existing);
        await ChooseAsync(page, "Overrides cancellation deadline");
        await FillAsync(page, "Slot length", "");
        await FillAsync(page, "Cancellation deadline", "");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Enter 5 minutes to 1 day that divide", page.Find(".duration-field.mud-input-error").TextContent));
        Assert.Equal(30, (await LoadAsync("Laser cutter")).SlotMinutes);

        // The cleared slot length stays empty in its unit instead of showing 0 minutes.
        Assert.Equal("", Field(page, "Slot length").GetAttribute("value") ?? "");
        Assert.Equal("minutes", UnitTexts(page)[0]);
    }

    private static List<string> UnitTexts(IRenderedComponent<ResourceEdit> page) =>
        [.. page.FindAll(".duration-field [role='combobox']").Where(i => i.GetAttribute("aria-label") == "Unit").Select(i => i.GetAttribute("value") ?? "")];

    [Fact]
    public async Task Overridden_price_starts_with_the_group_price_and_takes_a_day_price()
    {
        var page = await NewPrinterAsync();
        await ChooseAsync(page, "Overrides price");
        Assert.Equal("3.00", Field(page, "Price").GetAttribute("value"));
        Assert.Equal("per hour", UnitText(page));

        await FillAsync(page, "Price", "20");
        await SelectAsync(page, "Unit", "per day", 0);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var saved = await LoadAsync("3D printer");
        Assert.Equal((20m, PriceUnit.Day, ResourceOverrides.Price), (saved.Price, saved.PriceUnit, saved.Overrides));
    }

    [Theory]
    [InlineData("12.5")]
    [InlineData("12,5")]
    public async Task German_price_takes_point_or_comma_and_shows_a_comma(string input)
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        var page = Render(_existing);

        await FillAsync(page, "Preis", input);
        await FillAsync(page, "Name", "Laser cutter 2");
        await ClickAsync(page, "Speichern");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        Assert.Equal(12.5m, (await LoadAsync("Laser cutter 2")).Price);
        Assert.Equal("12,50", Field(Render(_existing), "Preis").GetAttribute("value"));
    }

    [Fact]
    public async Task German_price_entered_again_with_a_point_is_shown_with_a_comma()
    {
        var id = await ResourceAsync("Sewing machine", r => r.Price = 12.5m);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        var page = Render(id);

        await FillAsync(page, "Preis", "12.5");
        await page.InvokeAsync(() => Field(page, "Preis").BlurAsync(new()));

        page.WaitForAssertion(() => Assert.Equal("12,50", Field(page, "Preis").GetAttribute("value")));
    }

    [Fact]
    public async Task Day_price_is_shown_in_the_form()
    {
        var id = await ResourceAsync("Sewing machine", r => (r.Price, r.PriceUnit) = (20m, PriceUnit.Day));

        var page = Render(id);

        Assert.Equal("20.00", Field(page, "Price").GetAttribute("value"));
        Assert.Equal("per day", UnitText(page));
    }

    [Fact]
    public async Task Invalid_price_is_shown_at_the_price_field()
    {
        var page = await NewPrinterAsync();
        await ChooseAsync(page, "Overrides price");
        await FillAsync(page, "Price", "-1");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("mud-input-error", page.Find(".price-field .mud-input").ClassName));
        Assert.Equal(0, await DbAsync(db => db.Resources.CountAsync(r => r.Name == "3D printer")));
    }

    private static string? UnitText(IRenderedComponent<ResourceEdit> page) =>
        page.Find("[role='combobox'][aria-label='Unit']").Closest(".mud-input-control")!.QuerySelector("input")?.GetAttribute("value");

    [Fact]
    public void Unknown_resource_is_not_found() =>
        Assert.Contains("Resource not found.", RenderPage<ResourceEdit>(p => p.Add(x => x.Id, 999)).WaitForElement(".mud-alert").TextContent);

    [Fact]
    public async Task Member_form_shows_only_name_description_and_set()
    {
        var setId = await ResourceAsync("Prusa MK4", r => r.Instances = 2);
        var member = (await WithAsync<ResourceService, List<NamedItem<int>>>(s => s.GetMembersAsync(setId)))[0];

        var page = Render(member.Id);

        page.WaitForAssertion(() => Assert.Contains("Prusa MK4", page.Find("[data-testid='set']").OuterHtml));
        Assert.Empty(page.FindAll("[data-testid='group']"));
        Assert.Empty(page.FindAll("[data-testid='booking-fields']"));
        Assert.DoesNotContain("Options", page.Markup);
    }

    [Fact]
    public async Task Set_form_lists_its_members_and_adds_one()
    {
        var setId = await ResourceAsync("Prusa MK4", r => r.Instances = 2);

        var page = Render(setId);
        var members = page.Find("[data-testid='members']");
        Assert.Contains("Prusa MK4 1", members.TextContent);
        Assert.Contains("Prusa MK4 2", members.TextContent);

        await ClickAsync(page, "Add member");
        page.WaitForAssertion(() => Assert.Contains("Name is required.", page.Find("[data-testid='new-member']").TextContent));
        await FillAsync(page, "Name of the new member", "Prusa MK4 Back");
        await FillAsync(page, "Description of the new member", "Back row");
        await ClickAsync(page, "Add member");

        page.WaitForAssertion(() => Assert.Contains("Prusa MK4 Back", page.Find("[data-testid='members']").TextContent));
        Assert.Contains("Member \"Prusa MK4 Back\" added.", StatusMessages());
        Assert.Equal("Back row", (await LoadAsync("Prusa MK4 Back")).Description);
        var set = await LoadAsync("Prusa MK4");
        Assert.Equal(3, set.Instances);
        Assert.Equal((ResourceKind.Member, (int?)setId), ((await LoadAsync("Prusa MK4 Back")).Kind, (await LoadAsync("Prusa MK4 Back")).SetId));
    }

    [Fact]
    public async Task New_set_stays_open_and_offers_members_only_once_saved()
    {
        var page = await NewPrinterAsync();
        await page.InvokeAsync(() => page.FindAll("[role='combobox']").Single(i => i.GetAttribute("aria-label") == "Kind").Closest(".mud-input-control")!.MouseDownAsync(new()));
        Popovers!.WaitForAssertion(() => Assert.Equal(["Single resource", "Several interchangeable resources"],
            Popovers.FindAll(".mud-list-item").Select(i => i.TextContent.Trim())));
        await page.InvokeAsync(() => page.FindAll("[role='combobox']").Single(i => i.GetAttribute("aria-label") == "Kind").Closest(".mud-input-control")!.MouseDownAsync(new()));
        await SelectAsync(page, "Kind", "Several interchangeable resources");
        page.WaitForAssertion(() => Assert.Contains("Save the set to add members.", page.Markup));
        Assert.DoesNotContain(page.FindAll("a, button"), b => b.TextContent.Trim() == "Add member");
        await ClickAsync(page, "Save");

        var saved = await LoadAsync("3D printer");
        Assert.Equal((ResourceKind.Set, 0), (saved.Kind, saved.Instances));
        page.WaitForAssertion(() => Assert.EndsWith($"/resources/{saved.Id}", Navigation.Uri));
    }

    [Fact]
    public async Task Resource_changed_to_a_set_offers_members_only_after_saving()
    {
        var id = await ResourceAsync("Bambu X1");
        var page = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        await SelectAsync(page, "Kind", "Several interchangeable resources");
        page.WaitForAssertion(() => Assert.Contains("Save the set to add members.", page.Markup));
        Assert.DoesNotContain(page.FindAll("a, button"), b => b.TextContent.Trim() == "Add member");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains(page.FindAll("a, button"), b => b.TextContent.Trim() == "Add member"));
    }
}
