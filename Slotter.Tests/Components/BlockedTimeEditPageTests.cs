using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Components.Pages.BlockedTimes;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>The blocked time form: create, conflicting bookings on its page, copy, end now and delete (blocks).</summary>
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
        var result = await WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.SaveAsync(User, null, null, new BlockedTimeInput([_laser], start, end, null, reason)));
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

        page.WaitForAssertion(() => Assert.EndsWith("/blocks", Navigation.Uri));
        Assert.Contains("Block saved.", StatusMessages());
        var blocked = Assert.Single(await AllAsync());
        Assert.Null(blocked.End);
    }

    [Fact]
    public async Task Back_returns_to_the_calendar_it_was_opened_from()
    {
        var id = await BlockedAsync(Monday.AddHours(8), Monday.AddHours(18));
        Navigation.NavigateTo($"blocks/{id}?returnUrl=calendar%3Fview%3Dweek");

        var page = Render(id);

        Assert.Equal("calendar?view=week", page.Find("a[aria-label='Back']").GetAttribute("href"));
        Assert.Equal("calendar?view=week", page.FindAll("a").Single(a => a.TextContent.Trim() == "Back").GetAttribute("href"));
    }

    [Fact]
    public async Task Saving_and_deleting_return_to_the_calendar_it_was_opened_from()
    {
        var id = await BlockedAsync(Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18));
        Navigation.NavigateTo($"blocks/{id}?returnUrl=calendar%3Fview%3Dweek");
        var page = Render(id);

        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.EndsWith("/calendar?view=week", Navigation.Uri));

        Navigation.NavigateTo($"blocks/{id}?returnUrl=calendar%3Fview%3Dweek");
        page = Render(id);
        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;
        page.WaitForAssertion(() => Assert.EndsWith("/calendar?view=week", Navigation.Uri));
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public async Task Saving_over_a_booking_keeps_the_calendar_as_return_target()
    {
        await BookAsync(_ben, _laser, Monday.AddHours(13), Monday.AddHours(14));
        Navigation.NavigateTo("blocks/new?returnUrl=calendar");
        var page = Render();
        await SelectAsync(page, "Resources", "Laser cutter");
        await FillAsync(page, "Reason", "Maintenance");

        await ClickAsync(page, "Save");

        var id = Assert.Single(await AllAsync()).Id;
        page.WaitForAssertion(() => Assert.EndsWith($"/blocks/{id}?returnUrl=calendar", Navigation.Uri));
    }

    [Fact]
    public async Task Missing_reason_and_resources_are_reported()
    {
        var page = Render();

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Contains("Enter a reason.", page.Markup);
        Assert.Contains("Select at least one resource.", page.Markup);
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public async Task Group_selects_its_resources_and_instances_can_be_limited()
    {
        var group = await SaveGroupAsync(new ResourceGroup { Name = "Lasers" });
        var second = await ResourceAsync("Second laser", r => { r.GroupId = group.Id; r.Instances = 2; });
        var page = Render();

        await page.InvokeAsync(() => page.FindAll(".mud-chip").Single(c => c.TextContent.Contains("Lasers")).ClickAsync(new()));
        var allInstances = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("All instances")).QuerySelector("input")!;
        await page.InvokeAsync(() => allInstances.ChangeAsync(new() { Value = false }));
        await FillAsync(page, "Reason", "Maintenance");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocks", Navigation.Uri));
        var blocked = await DbAsync(db => db.BlockedTimes.Include(b => b.Resources).AsNoTracking().SingleAsync());
        Assert.Equal([second], blocked.Resources.Select(r => r.ResourceId));
        Assert.Equal(1, blocked.Instances);
    }

    [Fact]
    public async Task Instances_follow_the_resources_and_stop_at_their_most_instances()
    {
        await ResourceAsync("Printer", r => r.Instances = 4);
        var page = Render();
        await SelectAsync(page, "Resources", "Printer");
        var allInstances = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("All instances")).QuerySelector("input")!;
        await page.InvokeAsync(() => allInstances.ChangeAsync(new() { Value = false }));

        var markup = page.Markup;
        Assert.True(markup.IndexOf("Blocked instances", StringComparison.Ordinal) < markup.IndexOf("Start date", StringComparison.Ordinal));
        await FillAsync(page, "Blocked instances", "99");
        await FillAsync(page, "Reason", "Maintenance");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocks", Navigation.Uri));
        Assert.Equal(4, Assert.Single(await AllAsync()).Instances);
    }

    [Fact]
    public async Task Named_instances_can_be_selected_and_are_shown_again()
    {
        var printer = await ResourceAsync("Prusa MK4", r => { r.Instances = 3; r.NamedInstances = [new() { Name = "A" }, new() { Name = "B" }, new() { Name = "C" }]; });
        var page = Render();
        await SelectAsync(page, "Resources", "Prusa MK4");
        await ChooseAsync(page, "All instances");
        await ChooseAsync(page, "Select instances");
        await page.InvokeAsync(() => page.FindAll("[data-testid='instance-selection'] .mud-chip").Single(c => c.TextContent.Trim() == "B").ClickAsync(new()));
        await FillAsync(page, "Reason", "Broken nozzle");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocks", Navigation.Uri));
        var blocked = await DbAsync(db => db.BlockedTimes.AsNoTracking().SingleAsync());
        Assert.Null(blocked.Instances);
        Assert.Equal(["B"], blocked.SelectedInstances.Select(i => i.InstanceName));
        Assert.Equal(printer, blocked.SelectedInstances.Single().ResourceId);

        var edit = Render(blocked.Id);
        Assert.Contains("mud-chip-selected", edit.FindAll("[data-testid='instance-selection'] .mud-chip").Single(c => c.TextContent.Trim() == "B").ClassName);
    }

    [Fact]
    public async Task Selecting_no_instance_is_reported()
    {
        await ResourceAsync("Prusa MK4", r => r.Instances = 2);
        var page = Render();
        await SelectAsync(page, "Resources", "Prusa MK4");
        await ChooseAsync(page, "All instances");
        await ChooseAsync(page, "Select instances");
        await FillAsync(page, "Reason", "Broken nozzle");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Select at least one instance", page.Markup));
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public async Task Saving_over_a_booking_shows_the_block_page_where_it_can_be_cancelled()
    {
        var booking = await BookAsync(_ben, _laser, Monday.AddHours(13), Monday.AddHours(14));
        var page = Render();
        await SelectAsync(page, "Resources", "Laser cutter");
        await FillAsync(page, "Reason", "Maintenance");

        await ClickAsync(page, "Save");

        var id = Assert.Single(await AllAsync()).Id;
        page.WaitForAssertion(() => Assert.EndsWith($"/blocks/{id}", Navigation.Uri));
        Assert.Contains("Block saved. 1 booking conflicts with it.", StatusMessages());
        Assert.False(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == booking && b.CancelledAt != null)));

        page = Render(id);
        Assert.Contains("Conflicting bookings", page.Markup);
        await FillAsync(page, "Reason", "Broken laser tube");
        var cancel = page.InvokeAsync(() => page.Find($"[data-testid=cancel-{booking}]").ClickAsync(new()));
        await AnswerDialogAsync("Cancel booking");
        await cancel;

        page.WaitForAssertion(() => Assert.DoesNotContain("Conflicting bookings", page.Markup));
        Assert.Contains("Booking cancelled.", StatusMessages());
        Assert.True(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == booking && b.CancelledAt != null)));
        Assert.Equal("Broken laser tube", Field(page, "Reason").GetAttribute("value"));
    }

    [Fact]
    public async Task Changing_a_block_into_two_bookings_stays_on_its_page()
    {
        await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(15), Monday.AddDays(1).AddHours(16));
        var id = await BlockedAsync(Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(12));
        var page = Render(id);
        Assert.DoesNotContain("Conflicting bookings", page.Markup);

        await FillAsync(page, "End time", "18:00");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Conflicting bookings", page.Markup));
        Assert.Contains("Block saved. 2 bookings conflict with it.", StatusMessages());
        Assert.Equal(2, page.FindAll("[data-testid^=cancel-]").Count);
    }

    [Fact]
    public async Task Cancelling_a_booking_that_no_longer_conflicts_is_reported()
    {
        var booking = await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        var id = await BlockedAsync(Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18));
        var page = Render(id);
        await WithAsync<BlockedTimeService, BlockedTimeResult>(async s =>
            await s.SaveAsync(User, id, (await s.GetAsync(User, id))!.ChangedAt,
                new BlockedTimeInput([_laser], Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(12), null, "Maintenance")));

        var cancel = page.InvokeAsync(() => page.Find($"[data-testid=cancel-{booking}]").ClickAsync(new()));
        await AnswerDialogAsync("Cancel booking");
        await cancel;

        page.WaitForAssertion(() => Assert.Contains("The booking no longer conflicts with this block.", StatusMessages()));
        Assert.DoesNotContain("Conflicting bookings", page.Markup);
        Assert.False(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == booking && b.CancelledAt != null)));
    }

    [Fact]
    public async Task Copy_fills_the_form()
    {
        var id = await BlockedAsync(Monday.AddDays(1).AddHours(8), Monday.AddDays(1).AddHours(18), "Service");
        Navigation.NavigateTo($"blocks/new?copy={id}");
        var page = Render();

        Assert.Equal("Service", Field(page, "Reason").GetAttribute("value"));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/blocks", Navigation.Uri));
        Assert.Equal(2, (await AllAsync()).Count(b => b.Reason == "Service"));
    }

    [Fact]
    public async Task Running_blocked_time_ends_now()
    {
        var id = await BlockedAsync(Monday.AddHours(8), null);
        var page = Render(id);

        await ClickAsync(page, "End now");

        Assert.Contains("Block ended.", StatusMessages());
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

        page.WaitForAssertion(() => Assert.EndsWith("/blocks", Navigation.Uri));
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public void Unknown_blocked_time_shows_not_found()
    {
        var page = RenderPage<BlockedTimeEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Block not found.", page.Markup));
    }
}
