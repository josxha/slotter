using AngleSharp.Html.Parser;
using Slotter.Authorization;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>Navigation entries on the top level, management entries under the heading of their category, filtered by permission.</summary>
public sealed class NavMenuTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public async Task InitializeAsync() => await _factory.CreateUserAsync("admin");

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    /// <summary>Headings with the hrefs of their entries, and the hrefs of the entries outside a heading.</summary>
    private async Task<(Dictionary<string, string[]> Categories, string[] Daily)> MenuAsync(params string[] permissions)
    {
        using var client = await _factory.SignedInClientAsync("jdoe", permissions);
        var document = new HtmlParser().ParseDocument(await client.GetStringAsync("/"));
        var nav = document.QuerySelector("nav")!;
        var groups = nav.QuerySelectorAll("[data-testid='nav-category']");
        var categories = groups.ToDictionary(
            g => g.QuerySelector("[data-testid='nav-category-heading']")!.TextContent.Trim(),
            g => g.QuerySelectorAll("a").Select(a => a.GetAttribute("href")!).ToArray());
        var daily = nav.QuerySelectorAll("a").Where(a => a.Closest("[data-testid='nav-category']") is null)
            .Select(a => a.GetAttribute("href")!).ToArray();
        return (categories, daily);
    }

    [Fact]
    public async Task Entries_under_category_headings()
    {
        var (categories, daily) = await MenuAsync(Permissions.ManageRoles, Permissions.ViewEventLog, Permissions.CleanUpData);

        Assert.Equal(["Users and roles", "System"], categories.Keys);
        Assert.Equal(["roles"], categories["Users and roles"]);
        Assert.Equal(["event-log", "data-cleanup"], categories["System"]);
        Assert.DoesNotContain("blocks", daily);
    }

    [Fact]
    public async Task Blocked_times_among_daily_entries()
    {
        var (categories, daily) = await MenuAsync(Permissions.ManageBlockedTimes);

        Assert.Empty(categories);
        Assert.Equal(["", "calendar", "bookings", "events", "projects", "blocks"], daily);
    }

    [Fact]
    public async Task Resources_heading_in_category_order()
    {
        var (categories, _) = await MenuAsync(Permissions.ManageResources, Permissions.ManageOpeningHours, Permissions.ViewStatistics);

        Assert.Equal(["resources", "resource-groups", "resource-options", "booking-fields", "opening-hours", "statistics"],
            Assert.Single(categories, c => c.Key == "Resources").Value);
    }

    [Fact]
    public async Task Budgets_entry_for_permission_holders() =>
        Assert.Equal(["budgets"], (await MenuAsync(Permissions.CreateBudgets)).Categories["Budgets"]);

    [Fact]
    public async Task No_budgets_entry_without_permission_or_budget() =>
        Assert.DoesNotContain("Budgets", (await MenuAsync()).Categories.Keys);
}
