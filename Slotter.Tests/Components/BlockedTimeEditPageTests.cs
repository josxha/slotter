using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Components.Pages.BlockedTimes;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>The blocked time form: create, conflicts with bookings, copy, end now and delete (blocked-times).</summary>
public sealed class BlockedTimeEditPageTests : PageTestContext
{
    private int _laser;
    private ApplicationUser _ben = default!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
        _ben = await App.CreateUserAsync("ben", Permissions.BookResources);
    }

    private IRenderedComponent<BlockedTimeEdit> Render(int? id = null)
    {
        var page = RenderPage<BlockedTimeEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }


    private async Task<int> BlockedAsync(DateTime start, DateTime? end, string reason = "Maintenance")
    {
        var result = await WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.SaveAsync(User, null, null, new BlockedTimeInput([_laser], start, end, null, reason), null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        return result.Id!.Value;
    }

    private Task<List<BlockedTime>> AllAsync() => DbAsync(db => db.BlockedTimes.AsNoTracking().ToListAsync());

    [Fact]
    public async Task New_blocked_time_from_now_until_further_notice()
    {
        var page = Render();
        await SelectAsync(page, "Resources", "Laser cutter");
        await FillAsync(page, "Reason", "Maintenance");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocked-times", Navigation.Uri));
        Assert.Contains("Blocked time saved.", Snackbars());
        var blocked = Assert.Single(await AllAsync());
        Assert.Null(blocked.End);
    }

    [Fact]
    public async Task Missing_reason_and_resources_are_reported()
    {
        var page = Render();

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", Snackbars()));
        Assert.Contains("Enter a reason.", page.Markup);
        Assert.Contains("Select at least one resource.", page.Markup);
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public async Task Group_selects_its_resources_and_instances_can_be_limited()
    {
        var group = await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "Lasers" }));
        var second = await ResourceAsync("Second laser", r => { r.GroupId = group.Id; r.Instances = 2; });
        var page = Render();

        await page.InvokeAsync(() => page.FindAll(".mud-chip").Single(c => c.TextContent.Contains("Lasers")).ClickAsync(new()));
        var allInstances = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("All instances")).QuerySelector("input")!;
        await page.InvokeAsync(() => allInstances.ChangeAsync(new() { Value = false }));
        await FillAsync(page, "Reason", "Maintenance");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocked-times", Navigation.Uri));
        var blocked = await DbAsync(db => db.BlockedTimes.Include(b => b.Resources).AsNoTracking().SingleAsync());
        Assert.Equal([second], blocked.Resources.Select(r => r.ResourceId));
        Assert.Equal(1, blocked.Instances);
    }

    [Fact]
    public async Task Conflicting_booking_is_cancelled_after_confirmation()
    {
        var booking = await BookAsync(_ben, _laser, Monday.AddHours(13), Monday.AddHours(14));
        var page = Render();
        await SelectAsync(page, "Resources", "Laser cutter");
        await FillAsync(page, "Reason", "Maintenance");

        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Affected bookings", page.Markup));
        await ClickAsync(page, "Abort");
        Assert.DoesNotContain("Affected bookings", page.Markup);

        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Affected bookings", page.Markup));
        await ClickAsync(page, "Cancel all");
        await ClickAsync(page, "Confirm and save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocked-times", Navigation.Uri));
        Assert.Contains("Blocked time saved, 1 booking(s) cancelled.", Snackbars());
        Assert.True(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == booking && b.CancelledAt != null)));
    }

    [Fact]
    public async Task Copy_fills_the_form()
    {
        var id = await BlockedAsync(Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18), "Service");
        Navigation.NavigateTo($"blocked-times/new?copy={id}");
        var page = Render();

        Assert.Equal("Service", Field(page, "Reason").GetAttribute("value"));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocked-times", Navigation.Uri));
        Assert.Equal(2, (await AllAsync()).Count(b => b.Reason == "Service"));
    }

    [Fact]
    public async Task Running_blocked_time_ends_now()
    {
        var id = await BlockedAsync(Monday.AddHours(8), null);
        var page = Render(id);

        await ClickAsync(page, "End now");

        Assert.Contains("Blocked time ended.", Snackbars());
        Assert.NotNull(Assert.Single(await AllAsync()).End);
    }

    [Fact]
    public async Task Delete_after_confirmation()
    {
        var id = await BlockedAsync(Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18));
        var page = Render(id);

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.EndsWith("/blocked-times", Navigation.Uri));
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public void Unknown_blocked_time_shows_not_found()
    {
        var page = RenderPage<BlockedTimeEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Blocked time not found.", page.Markup));
    }
}
