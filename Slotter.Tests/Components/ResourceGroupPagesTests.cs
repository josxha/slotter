using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

/// <summary>Group list and group form (resource-groups).</summary>
public sealed class ResourceGroupPagesTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private async Task<int> GroupAsync(string name)
    {
        var result = await SaveGroupAsync(new ResourceGroup { Name = name });
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private Task<List<string>> NamesAsync() => DbAsync(db => db.ResourceGroups.Select(g => g.Name).ToListAsync());

    [Fact]
    public async Task New_and_edited_group_are_saved()
    {
        // The only opening hours are preselected as default.
        await LabAsync();
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Name", "Printers");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.EndsWith("/resource-groups", Navigation.Uri));

        var id = await DbAsync(db => db.ResourceGroups.Select(g => g.Id).SingleAsync());
        var edit = RenderPage<ResourceGroupEdit>(p => p.Add(x => x.Id, id));
        edit.WaitForElement("input");
        await FillAsync(edit, "Name", "3D printers");
        await ClickAsync(edit, "Save");

        await EventuallyAsync(async () => (await NamesAsync()).SequenceEqual(["3D printers"]));
    }

    [Fact]
    public async Task New_group_saves_its_booking_defaults()
    {
        await LabAsync();
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("input");
        Assert.Equal("Lab", page.FindAll("[role='combobox']").Single(c => c.GetAttribute("aria-label") == "Default opening hours")
            .Closest(".mud-input-control")!.QuerySelector("input")!.GetAttribute("value"));
        await FillAsync(page, "Name", "Printers");
        await FillAsync(page, "Price", "4");
        await ChooseAsync(page, "Holders of selected roles");
        await SelectAsync(page, "Roles", "admin-role");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-groups", Navigation.Uri));
        var saved = await DbAsync(db => db.ResourceGroups.SingleAsync());
        Assert.Equal((4m, false, await LabAsync()), (saved.Defaults.Price, saved.Defaults.BookableByAll, saved.DefaultScheduleId));
        Assert.Single(saved.AccessRoles);
    }

    [Fact]
    public async Task Used_name_is_marked()
    {
        await GroupAsync("Printers");
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Name", "Printers");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".mud-input-error")));
        Assert.Contains("Not saved. Correct the marked errors.", StatusMessages());
    }

    [Fact]
    public void Unknown_group_shows_not_found()
    {
        var page = RenderPage<ResourceGroupEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Resource group not found.", page.Markup));
    }

    [Fact]
    public async Task List_deletes_after_confirmation()
    {
        var empty = RenderPage<ResourceGroupList>();
        empty.WaitForAssertion(() => Assert.Empty(empty.FindAll("table")));
        await GroupAsync("Printers");
        var page = RenderPage<ResourceGroupList>();
        page.WaitForElement("tbody tr");

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.Empty(page.FindAll("tbody tr")));
        Assert.Empty(await NamesAsync());
    }
}
