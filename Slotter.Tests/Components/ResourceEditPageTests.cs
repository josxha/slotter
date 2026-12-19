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
        await ChooseAsync(page, "Holders of selected roles");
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
    public async Task Durations_are_entered_with_a_unit_and_saved_in_minutes()
    {
        await DbAsync(db => db.Resources.Where(r => r.Id == _existing)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.CancellationDeadlineMinutes, 1440).SetProperty(r => r.BufferAfterMinutes, 60)));
        var page = Render(_existing);
        Assert.Equal("1", Field(page, "Cancellation deadline").GetAttribute("value"));
        // The empty minimum duration starts in the unit of the slot length (30 minutes).
        Assert.Equal(["minutes", "minutes", "days", "minutes", "hours"], UnitTexts(page));

        // Slot length 2 hours, minimum duration 1 day, buffer before 120 minutes; the buffer after keeps its unit hours.
        await FillAsync(page, "Slot length", "2");
        await SelectAsync(page, "Unit", "hours", 0);
        await FillAsync(page, "Minimum duration", "1");
        await SelectAsync(page, "Unit", "days", 1);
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
        var slotUnit = page.FindAll("[role='combobox']").First(i => i.GetAttribute("aria-label") == "Unit");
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
        [.. page.FindAll("[role='combobox']").Where(i => i.GetAttribute("aria-label") == "Unit").Select(i => i.GetAttribute("value") ?? "")];

    [Fact]
    public void Unknown_resource_is_not_found() =>
        Assert.Contains("Resource not found.", RenderPage<ResourceEdit>(p => p.Add(x => x.Id, 999)).WaitForElement(".mud-alert").TextContent);
}
