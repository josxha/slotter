using AngleSharp.Dom;
using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Components.Pages.DataCleanup;

namespace Slotter.Tests.Components;

/// <summary>The data cleanup page: counts per section, mode, cutoff and running a cleanup (data-cleanup).</summary>
public sealed class DataCleanupPageTests : PageTestContext
{
    private int _booking;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var admin = await SignInAsync("admin", [.. Permissions.All]);
        var laser = await ResourceAsync("Laser cutter");
        // A booking two years back, arranged with the clock set back.
        Clock.SetLocal(new DateTime(2025, 1, 6, 9, 0, 0));
        _booking = await BookAsync(admin, laser, new DateTime(2025, 1, 6, 13, 0, 0), new DateTime(2025, 1, 6, 14, 0, 0));
        Clock.SetLocal(Monday.AddHours(9));
    }

    private static IElement Section(IRenderedComponent<DataCleanupPage> page, string title) =>
        page.FindAll(".mud-paper").Single(p => p.QuerySelector("h6")?.TextContent.Trim() == title);

    [Fact]
    public async Task Old_bookings_are_counted_and_deleted_after_confirmation()
    {
        var page = RenderPage<DataCleanupPage>();
        page.WaitForAssertion(() => Assert.Contains("1 affected", Section(page, "Bookings").TextContent));

        await page.InvokeAsync(() => Section(page, "Bookings").QuerySelectorAll("input[type='radio']")[1].ClickAsync(new()));
        page.WaitForAssertion(() => Assert.Contains("1 affected", Section(page, "Bookings").TextContent));
        var run = page.InvokeAsync(() => Section(page, "Bookings").QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "Clean up")
            .ClickAsync(new()));
        await AnswerDialogAsync("Clean up");
        await run;

        Assert.Contains("1 records cleaned up.", StatusMessages());
        Assert.False(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == _booking)));
    }

    [Fact]
    public async Task Earlier_cutoff_counts_nothing()
    {
        var page = RenderPage<DataCleanupPage>();
        page.WaitForAssertion(() => Assert.Contains("1 affected", Section(page, "Bookings").TextContent));

        await page.InvokeAsync(() => Section(page, "Bookings").QuerySelector("input")!.ChangeAsync(new() { Value = "01/01/2024" }));

        page.WaitForAssertion(() => Assert.Contains("0 affected", Section(page, "Bookings").TextContent), TimeSpan.FromSeconds(5));
        Assert.True(Section(page, "Bookings").QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "Clean up").HasAttribute("disabled"));
    }
}
