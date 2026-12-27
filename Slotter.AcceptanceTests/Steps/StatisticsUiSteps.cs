using System.Globalization;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.Users;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Statistics page. Bookings "in the period" are on Monday 2030-01-07 from 13:00 (today is Monday 2030-01-14). The page is opened by a
/// user who holds "View statistics" unless a step names one.
/// </summary>
[Binding]
[Scope(Feature = "usage-statistics-ui")]
public sealed class StatisticsUiSteps(SlotterDriver driver)
{
    private const string Viewer = "analyst";

    private void DefineDepartment()
    {
        if (!driver.HasServerStarted)
        {
            driver.Configure("Users:Attributes:0:Key", "department");
            driver.Configure("Users:Attributes:0:Label", "Department");
            driver.Configure("Users:Attributes:0:Statistics", "true");
        }
    }

    private async Task<IPage> OpenAsync(string path = "/statistics")
    {
        if (driver.Actor is null)
        {
            await driver.EnsureUserAsync(Viewer, Permissions.ViewStatistics);
        }

        await driver.ActAsync();
        var page = await driver.GotoAsync(path);
        await Expect(page.GetByTestId("statistics-table").Or(page.GetByTestId("statistics-invalid-period"))).ToBeVisibleAsync();
        return page;
    }

    /// <summary>Makes the viewer the acting user, for scenarios that open the page with "the user opens".</summary>
    private Task ViewerAsync() => driver.Actor is null ? driver.EnsureUserAsync(Viewer, Permissions.ViewStatistics) : Task.CompletedTask;

    private async Task BookAsync(string resource, int hours, int day = 0, string userName = "jdoe", IReadOnlyList<int>? values = null)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        await driver.CreateResourceAsync(resource);
        await driver.BookAsync(userName, resource, driver.Day(-7 + day, 13), driver.Day(-7 + day, 13 + hours), valueIds: values);
    }

    private async Task DepartmentAsync(string userName, string department)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        await using var db = await driver.DbAsync();
        db.UserAttributeValues.Add(new UserAttributeValue { UserId = driver.User(userName).Id, Key = "department", Value = department });
        await db.SaveChangesAsync();
    }

    private static async Task SelectAsync(IPage page, string label, string option)
    {
        await page.Locator(".mud-select").Filter(new() { HasText = label }).First.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).ClickAsync();
    }

    private async Task FilterAsync(IPage page, string dimension, string value)
    {
        var panel = page.GetByText(driver.Text("Statistics_Filters"), new() { Exact = true });
        if (await page.Locator(".mud-select").Filter(new() { HasText = dimension }).CountAsync() == 0
            || !await page.Locator(".mud-select").Filter(new() { HasText = dimension }).First.IsVisibleAsync())
        {
            await panel.ClickAsync();
        }

        await SelectAsync(page, dimension, value);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByTestId("statistics-filter")).ToHaveTextAsync($"{dimension}: {value}");
    }

    private static ILocator Rows(IPage page) => page.GetByTestId("statistics-row");

    private static async Task<List<string>> CellsAsync(ILocator row) => [.. (await row.Locator("td, th").AllInnerTextsAsync()).Select(t => t.Trim())];

    // --- Page and period ---

    [Then(@"^the statistics for the last 30 days are shown$")]
    public async Task LastThirtyDays()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("statistics-table")).ToBeVisibleAsync();
        await Expect(page.GetByLabel(driver.Text("Statistics_From"), new() { Exact = true })).ToHaveValueAsync(driver.Server.Today.AddDays(-29).ToString("d", driver.Culture));
        await Expect(page.GetByLabel(driver.Text("Statistics_To"), new() { Exact = true })).ToHaveValueAsync(driver.Server.Today.ToString("d", driver.Culture));
    }

    [When(@"^the user sets the from date after the to date$")]
    public async Task FromAfterTo()
    {
        var page = await OpenAsync();
        var from = page.GetByLabel(driver.Text("Statistics_From"), new() { Exact = true });
        await from.FillAsync(driver.Server.Today.AddDays(7).ToString("d", driver.Culture));
        await from.PressAsync("Tab");
    }

    [Then(@"^a message ""The start date must not be after the end date"" is shown$")]
    public async Task InvalidPeriod() =>
        await Expect((await driver.PageAsync()).GetByTestId("statistics-invalid-period")).ToHaveTextAsync(driver.Text("Statistics_InvalidPeriod"));

    // --- Scope and table ---

    [Given(@"^resources in groups ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ResourcesInGroups(string first, string second)
    {
        foreach (var group in new[] { first, second })
        {
            var id = await driver.GroupAsync(group);
            await driver.CreateResourceAsync($"{group} resource", configure: r => r.GroupId = id);
        }
    }

    [When(@"^the user selects the scope ""([^""]+)""$")]
    public async Task SelectsScope(string name)
    {
        var page = await OpenAsync();
        await SelectScopeAsync(page, name);
    }

    private async Task SelectScopeAsync(IPage page, string name)
    {
        var option = driver.ResourceNames.Contains(name) && !name.EndsWith(" resource", StringComparison.Ordinal) && !await IsGroupAsync(name)
            ? name
            : driver.Text("Statistics_GroupScope", name);
        await SelectAsync(page, driver.Text("Statistics_Scope"), option);
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex(@"(group|resource)=\d+"));
    }

    private async Task<bool> IsGroupAsync(string name)
    {
        await using var db = await driver.DbAsync();
        return db.ResourceGroups.Any(g => g.Name == name);
    }

    [Then(@"^the table lists only the resources of ""([^""]+)""$")]
    public async Task OnlyGroup(string group)
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page).First).ToContainTextAsync($"{group} resource");
    }

    [Given(@"^""([^""]+)"" with (\d+) booked hours and ""([^""]+)"" with (\d+) booked hours in group ""([^""]+)""$")]
    public async Task InGroup(string first, int firstHours, string second, int secondHours, string group)
    {
        await ViewerAsync();
        var id = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(first, configure: r => r.GroupId = id);
        await driver.CreateResourceAsync(second, configure: r => r.GroupId = id);
        await BookAsync(first, firstHours);
        await BookAsync(second, secondHours, day: 1);
    }

    [Then(@"^the table shows ""([^""]+)"", ""([^""]+)"" and a sum row ""([^""]+)"" with (\d+) booked hours$")]
    public async Task TableShows(string first, string second, string group, int hours)
    {
        var page = await driver.PageAsync();
        // Retrying assertions: the table may render again after the first rows appear, which empties a one-time snapshot.
        await Expect(Rows(page).Locator("td:first-child")).ToHaveTextAsync([first, second]);
        var sum = page.GetByTestId("statistics-sum").Locator("td, th");
        await Expect(sum.Nth(0)).ToHaveTextAsync(group);
        await Expect(sum.Nth(2)).ToHaveTextAsync(hours.ToString(driver.Culture));
    }

    // --- Charts ---

    [Given(@"^bookings of ""([^""]+)"" with option ""([^""]+)"" in the period$")]
    public async Task OptionBookings(string resource, string option)
    {
        var optionId = await driver.OptionAsync(option, new ResourceOptionValue { Name = "0.4 mm" }, new ResourceOptionValue { Name = "0.6 mm" });
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = optionId }]);
        var values = (await driver.WithAsync<ResourceOptionService, ResourceOption?>(s => s.GetAsync(optionId)))!.Values;
        await BookAsync(resource, 2, values: [values[0].Id]);
        await BookAsync(resource, 1, day: 1, values: [values[1].Id]);
    }

    [When(@"^the user selects the scope ""([^""]+)"" and the breakdown ""([^""]+)""$")]
    public async Task ScopeAndBreakdown(string resource, string dimension)
    {
        var page = await OpenAsync();
        await SelectScopeAsync(page, resource);
        await SelectAsync(page, driver.Text("Statistics_Breakdown"), dimension);
        await Expect(page.GetByLabel(driver.Text("Statistics_Breakdown"), new() { Exact = true })).ToHaveValueAsync(dimension);
    }

    [Then(@"^a chart ""([^""]+)"" with its values is shown$")]
    public async Task ChartShown(string title)
    {
        var page = await driver.PageAsync();
        var chart = page.Locator($"[data-testid='statistics-chart'][data-title='{title}']");
        await Expect(chart.Locator("svg").First).ToBeVisibleAsync();
        await chart.GetByText(driver.Text("Statistics_ShowValues"), new() { Exact = true }).ClickAsync();
        await Expect(chart.GetByTestId("statistics-chart-value")).ToHaveCountAsync(2);
        await Expect(chart.GetByTestId("statistics-chart-value").First).ToContainTextAsync("0.4 mm");
    }

    [Given(@"^no booking in the period$")]
    public async Task NoBooking()
    {
        await ViewerAsync();
        await driver.CreateResourceAsync("Laser cutter");
    }

    [Then(@"^the message ""No bookings in this period"" is shown$")]
    public async Task Empty() =>
        await Expect((await driver.PageAsync()).GetByTestId("statistics-empty")).ToHaveTextAsync(driver.Text("Statistics_NoBookings"));

    // --- Filters and URL ---

    [Given(@"^bookings by users of ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ByDepartments(string first, string second)
    {
        DefineDepartment();
        await DepartmentAsync("anna", first);
        await DepartmentAsync("ben", second);
        await BookAsync("Laser cutter", 2, userName: "anna");
        await BookAsync("Laser cutter", 1, day: 1, userName: "ben");
    }

    [When(@"^the user filters ""([^""]+)"" by ""([^""]+)""$")]
    public async Task Filters(string dimension, string value) => await FilterAsync(await OpenAsync(), dimension, value);

    [Then(@"^the table counts only bookings by users of ""Physics""$")]
    public async Task CountsPhysics()
    {
        var total = (await driver.PageAsync()).GetByTestId("statistics-total");
        await Expect(total.Locator("td").Nth(1)).ToHaveTextAsync(2.ToString(driver.Culture));
        Assert.Equal("1", (await CellsAsync(total))[1]);
    }

    [Given(@"^the user filtered ""([^""]+)"" by ""([^""]+)"" for scope ""([^""]+)""$")]
    public async Task Filtered(string dimension, string value, string group)
    {
        DefineDepartment();
        var id = await driver.GroupAsync(group);
        await driver.CreateResourceAsync("Prusa MK4", configure: r => r.GroupId = id);
        await DepartmentAsync("anna", value);
        await BookAsync("Prusa MK4", 2, userName: "anna");
        var page = await OpenAsync();
        await SelectScopeAsync(page, group);
        await FilterAsync(page, dimension, value);
    }

    [When(@"^the user opens the page URL again$")]
    public async Task OpensAgain()
    {
        var url = new Uri((await driver.PageAsync()).Url).PathAndQuery;
        await driver.GotoAsync("/");
        await OpenAsync(url);
    }

    [Then(@"^scope ""([^""]+)"" and filter ""([^""]+)"" = ""([^""]+)"" are selected$")]
    public async Task Selected(string group, string dimension, string value)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Statistics_Scope"), new() { Exact = true }))
            .ToHaveValueAsync(driver.Text("Statistics_GroupScope", group));
        await Expect(page.GetByTestId("statistics-filter")).ToHaveTextAsync($"{dimension}: {value}");
    }

    // --- Export ---

    [When(@"^the user exports the statistics from (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public async Task Exports(string from, string to)
    {
        await driver.CreateResourceAsync("Laser cutter");
        var page = await OpenAsync($"/statistics?from={from}&to={to}");
        _download = await page.RunAndWaitForDownloadAsync(() =>
            page.GetByRole(AriaRole.Link, new() { Name = driver.Text("Statistics_Export") }).ClickAsync());
    }

    private IDownload? _download;

    [Then(@"^a file ""([^""]+)"" is downloaded$")]
    public void Downloaded(string name) => Assert.Equal(name, _download!.SuggestedFilename);
}
