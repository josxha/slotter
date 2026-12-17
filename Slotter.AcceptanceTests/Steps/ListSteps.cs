using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Search, sort and copy on the list pages. The capability of the scenario decides which list is meant; a list with no arranged entries
/// gets the entries of its capability's catalog (<see cref="ResourceSteps.EnsureCatalogAsync"/>).
/// </summary>
[Binding]
public sealed class ListSteps(SlotterDriver driver, FeatureContext feature, ResourceSteps resources)
{
    private sealed record ListPage(string Path, string NameLabel, string Save);

    private ListPage List => feature.FeatureInfo.Title switch
    {
        "role-management-ui" => new("/roles", "Role_Form_Name", "Role_Form_Save"),
        "resource-management-ui" => new("/resources", "Res_Form_Name", "Res_Form_Save"),
        "user-management-ui" => new("/users", "User_Field_UserName", "User_Form_Save"),
        "opening-hours-management-ui" => new("/opening-hours", "OH_Form_Name", "OH_Form_Save"),
        "blocked-time-management-ui" => new("/blocked-times", "Blocked_Field_Reason", "Res_Form_Save"),
        var title => throw new InvalidOperationException($"No list page for {title}."),
    };

    /// <summary>Opens the list of the scenario's capability as the acting user.</summary>
    public async Task<IPage> OpenAsync()
    {
        if (feature.FeatureInfo.Title == "resource-management-ui")
        {
            await resources.EnsureCatalogAsync();
        }

        await driver.ActAsync();
        return await driver.GotoAsync(List.Path);
    }

    /// <summary>Types into the search field of the list that is open, or of the scenario's list.</summary>
    [When(@"^the user searches ""([^""]+)""$")]
    public async Task Search(string text)
    {
        var page = await CurrentOrOpenAsync();
        await SearchField(page).FillAsync(text);
    }

    /// <summary>"An administrator" is the member of <c>Administrator</c> that arranged the data.</summary>
    [When(@"^(the user|an administrator) sorts by ([\w ]+) (ascending|descending)$")]
    public Task Sort(string who, string column, string direction) => SortAndSearch(who, column, direction, null);

    [When(@"^(the user|an administrator) sorts by ([\w ]+) (ascending|descending) and searches ""([^""]+)""$")]
    public async Task SortAndSearch(string who, string column, string direction, string? text)
    {
        // Another user may have opened the list before; the administrator opens it again.
        IPage page;
        if (who == "an administrator")
        {
            await driver.ActAsAdministratorAsync();
            page = await OpenAsync();
        }
        else
        {
            page = await CurrentOrOpenAsync();
        }

        await SortAsync(page, column, direction);
        if (!string.IsNullOrEmpty(text))
        {
            await SearchField(page).FillAsync(text);
        }
    }

    /// <summary>Sorts the grid on <paramref name="page"/> by the column titled <paramref name="column"/> (case ignored).</summary>
    public static async Task SortAsync(IPage page, string column, string direction)
    {
        var title = new Regex("^" + Regex.Escape(column) + "$", RegexOptions.IgnoreCase);
        var header = page.Locator("thead th").Filter(new() { Has = page.GetByText(title) });
        var icon = header.Locator(".sort-direction-icon");
        // A server-side grid ignores sorting until its first load has finished; the rows show that it has.
        await Expect(DataRows(page).First).ToBeVisibleAsync();
        // The first click sorts ascending, the second descending.
        await header.GetByText(title).ClickAsync();
        await Expect(icon).ToHaveClassAsync(new Regex("mud-direction-asc"));
        if (direction == "descending")
        {
            await header.GetByText(title).ClickAsync();
            await Expect(icon).ToHaveClassAsync(new Regex("mud-direction-desc"));
        }
    }

    /// <summary>"It" is the entry the scenario arranged last.</summary>
    [When(@"^the user chooses ""copy"", renames it to ""([^""]+)"" and saves$")]
    public async Task CopyRenameSave(string name)
    {
        var page = await OpenCopyAsync(driver.Subject!);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text(List.NameLabel)), name);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text(List.Save), Exact = true }).ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(new Regex("/new"));
    }

    /// <summary>Opens the list and chooses "copy" on <paramref name="name"/>.</summary>
    public async Task<IPage> OpenCopyAsync(string name)
    {
        var page = await OpenAsync();
        await Row(page, name).GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy") }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/new\\?copy="));
        return page;
    }

    [Then(@"^the order is ((?:""[^""]+"", )*""[^""]+"")(?: with these values)?$")]
    public async Task Order(string names)
    {
        var expected = Patterns.Quoted(names).ToList();
        var page = await driver.PageAsync();
        // Accounts other steps needed, e.g. the acting user, may lie in between; every other row must be expected.
        // The list updates after the search debounce; retry until it shows the expected rows.
        List<string> listed = [];
        for (var attempt = 0; attempt < 50; attempt++)
        {
            listed = (await DataRows(page).Locator("td:first-child").AllInnerTextsAsync()).Select(t => t.Trim())
                .Where(t => expected.Contains(t) || !driver.IsIncidental(t)).ToList();
            if (listed.SequenceEqual(expected))
            {
                break;
            }

            await page.WaitForTimeoutAsync(100);
        }

        Assert.Equal(expected, listed);
        if (feature.FeatureInfo.Title == "resource-management-ui")
        {
            await resources.ExpectArrangedValuesAsync(page, expected);
        }
    }

    [Then(@"^""([^""]+)"" still exists$")]
    public async Task StillExists(string name)
    {
        var page = await driver.GotoAsync(List.Path);
        await Expect(Row(page, name)).ToBeVisibleAsync();
    }

    [Then(@"^the list says that no entries match the search or filters$")]
    public async Task NoMatches()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("List_NoMatches"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(DataRows(page)).ToHaveCountAsync(0);
    }

    /// <summary>Rows with an entry: their first cell links to it.</summary>
    public static ILocator DataRows(IPage page) =>
        page.Locator("tbody tr").Filter(new() { Has = page.Locator("td:first-child a") });

    public static ILocator Row(IPage page, string name) =>
        page.GetByRole(AriaRole.Row).Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }) });

    private ILocator SearchField(IPage page) =>
        page.GetByLabel(new Regex("^(" + Regex.Escape(driver.Text("List_Search")) + "|" + Regex.Escape(driver.Text("User_List_Search")) + ")$"));

    private async Task<IPage> CurrentOrOpenAsync()
    {
        var page = await driver.PageAsync();
        return new Uri(page.Url).AbsolutePath == List.Path ? page : await OpenAsync();
    }
}
