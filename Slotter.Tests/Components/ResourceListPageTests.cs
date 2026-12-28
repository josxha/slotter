using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

/// <summary>The resource list (resource-management-ui, app-layout "Prices with unit").</summary>
public sealed class ResourceListPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        await ResourceAsync("Laser cutter", r => r.Price = 5m);
        await ResourceAsync("Prusa MK4", r => r.Price = 1m);
        await ResourceAsync("Sewing machine", r => (r.Price, r.PriceUnit) = (20m, PriceUnit.Day));
    }

    [Fact]
    public async Task Prices_are_shown_with_their_unit_and_sorted_by_their_hourly_equivalent()
    {
        var page = RenderPage<ResourceList>();
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll("tbody tr").Count));
        Assert.Contains("€20.00 / day", Row(page, "Sewing machine"));
        Assert.Contains("€5.00 / hour", Row(page, "Laser cutter"));

        await page.InvokeAsync(() => page.FindAll("th").Single(th => th.TextContent.Contains("Price"))
            .QuerySelector(".sortable-column-header")!.ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.Equal(["Sewing machine", "Prusa MK4", "Laser cutter"],
            page.FindAll("tbody tr").Select(r => r.QuerySelector("td")!.TextContent.Trim())));
    }

    [Fact]
    public async Task Sets_expand_to_list_their_members()
    {
        await ResourceAsync("Bambu X1", r => r.Instances = 2);
        var page = RenderPage<ResourceList>();
        page.WaitForAssertion(() => Assert.Equal(4, page.FindAll("tbody tr").Count));
        Assert.DoesNotContain("Bambu X1 1", page.Markup);
        Assert.Single(page.FindAll("[data-testid='toggle-members']"));

        await page.InvokeAsync(() => page.Find("[data-testid='toggle-members']").Click());

        page.WaitForAssertion(() => Assert.Equal(["Bambu X1 1", "Bambu X1 2"],
            page.FindAll("[data-testid='members'] tr").Select(r => r.QuerySelector("td")!.TextContent.Trim())));
        Assert.Equal("true", page.Find("[data-testid='toggle-members']").GetAttribute("aria-expanded"));
    }

    private static string Row(IRenderedComponent<ResourceList> page, string name) =>
        page.FindAll("tbody tr").Single(r => r.TextContent.Contains(name)).TextContent;
}
