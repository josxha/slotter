using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Slotter.Authorization;
using Slotter.Components.Pages.EventLog;

namespace Slotter.Tests.Components;

/// <summary>Event log list, details and filters (event-log-ui).</summary>
public sealed class EventLogPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        await ResourceAsync("Laser cutter");
    }

    private static IReadOnlyList<string> Rows(IRenderedComponent<EventLogPage> page) =>
        page.FindAll("tbody tr.mud-table-row").Select(r => r.TextContent).ToList();

    [Fact]
    public async Task Row_shows_details_and_filters_narrow_the_list()
    {
        var page = RenderPage<EventLogPage>();
        page.WaitForAssertion(() => Assert.Contains(Rows(page), r => r.Contains("Laser cutter")));

        await page.InvokeAsync(() => page.FindAll("tbody tr.mud-table-row").First(r => r.TextContent.Contains("Laser cutter")).ClickAsync(new MouseEventArgs()));
        page.WaitForElement("button[aria-label='Hide details']");
        await ClickAsync(page, "Hide details");
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("button[aria-label='Hide details']")));

        await SelectAsync(page, "Category", "Opening hours");
        page.WaitForAssertion(() => Assert.DoesNotContain(Rows(page), r => r.Contains("Laser cutter")));
        await SelectAsync(page, "Minimum level", "Warning");
        page.WaitForAssertion(() => Assert.Contains("No events.", page.Markup));
        await ClickAsync(page, "Reset");
        page.WaitForAssertion(() => Assert.Contains(Rows(page), r => r.Contains("Laser cutter")));
    }
}
