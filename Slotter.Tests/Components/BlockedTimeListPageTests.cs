using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Components.Pages.BlockedTimes;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>The blocked time list: filters, blocked times of events, end now and delete (blocked-times).</summary>
public sealed class BlockedTimeListPageTests : PageTestContext
{
    private int _laser;
    private int _printer;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        var group = await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "Printers" }));
        _laser = await ResourceAsync("Laser cutter");
        _printer = await ResourceAsync("Printer", r => r.GroupId = group.Id);
    }

    private async Task BlockedAsync(int resource, DateTime start, DateTime? end, string reason)
    {
        var result = await WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.SaveAsync(User, null, null,
            new BlockedTimeInput([resource], start, end, null, reason), null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    private static IEnumerable<string> Rows(IRenderedComponent<BlockedTimeList> page) => page.FindAll("tbody tr").Select(r => r.TextContent);

    [Fact]
    public async Task Filters_by_period_resource_and_group()
    {
        await BlockedAsync(_laser, Monday.AddHours(8), null, "Repair");
        await BlockedAsync(_printer, Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18), "Toner");
        Clock.SetLocal(Monday.AddDays(-7));
        await BlockedAsync(_laser, Monday.AddDays(-7).AddHours(10), Monday.AddDays(-7).AddHours(12), "Old");
        Clock.SetLocal(Monday.AddHours(9));
        var page = RenderPage<BlockedTimeList>();
        page.WaitForElement("tbody tr");

        Assert.Equal(2, Rows(page).Count());
        Assert.Contains(Rows(page), r => r.Contains("Repair") && r.Contains("Running"));

        await SelectAsync(page, "Period", "Past");
        page.WaitForAssertion(() => Assert.Contains("Old", Assert.Single(Rows(page))));
        await SelectAsync(page, "Period", "All");
        page.WaitForAssertion(() => Assert.Equal(3, Rows(page).Count()));
        await SelectAsync(page, "Group", "Printers");
        page.WaitForAssertion(() => Assert.Contains("Toner", Assert.Single(Rows(page))));
        await SelectAsync(page, "Resource", "Laser cutter");
        page.WaitForAssertion(() => Assert.Contains("No blocked times.", page.Markup));
    }

    [Fact]
    public async Task Event_blocks_link_to_the_event()
    {
        var input = new EventInput("Laser course", null, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(15), null, null, User.UserId(),
            [new EventResourceInput(_laser, EventResourceMode.Block, null)]);
        Assert.True((await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null))).Succeeded);

        var page = RenderPage<BlockedTimeList>();
        page.WaitForElement("tbody tr");

        Assert.Contains("Event: Laser course", Assert.Single(Rows(page)));
        Assert.NotNull(page.Find("tbody a[href^='events/']"));
    }

    [Fact]
    public async Task End_now_and_delete()
    {
        await BlockedAsync(_laser, Monday.AddHours(8), null, "Repair");
        await BlockedAsync(_printer, Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18), "Toner");
        var page = RenderPage<BlockedTimeList>();
        page.WaitForElement("tbody tr");

        await ClickAsync(page, "End now");
        Assert.Contains("Blocked time ended.", Snackbars());

        var delete = page.InvokeAsync(() => page.FindAll("tbody tr").Single(r => r.TextContent.Contains("Toner"))
            .QuerySelector("button[aria-label='Delete']")!.ClickAsync(new()));
        await AnswerDialogAsync("Delete");
        await delete;

        Assert.Contains("Blocked time deleted.", Snackbars());
        Assert.False(await DbAsync(db => db.BlockedTimes.AnyAsync(b => b.Reason == "Toner")));
    }
}
