using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.Bookables;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Sets and members in the resource form.</summary>
public sealed partial class ResourceSteps
{
    [Given(@"^the set ""([^""]+)"" with (\d+) members$")]
    public async Task SetWithMembers(string set, int count) =>
        await driver.CreateSetAsync(set, Enumerable.Range(1, count).Select(i => $"{set} {i}"));

    [Given(@"^the member ""([^""]+)"" of the set ""([^""]+)""$")]
    public async Task MemberOfSet(string member, string set) => await driver.CreateSetAsync(set, [member]);

    [When(@"^the user expands ""([^""]+)"" in the list$")]
    public async Task Expands(string set)
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/resources");
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_List_ShowMembers", set), Exact = true }).ClickAsync();
    }

    [Then(@"^""([^""]+)"" and ""([^""]+)"" are listed below ""([^""]+)""$")]
    public async Task ListedBelow(string first, string second, string set)
    {
        var page = await driver.PageAsync();
        var members = page.Locator($"[data-testid=members][data-set='{driver.Resource(set)}'] tr td:first-child");
        await Expect(members).ToHaveTextAsync([first, second]);
        // The members' table follows the set's row.
        await Expect(ListSteps.Row(page, set).Locator("xpath=following-sibling::tr[1]").GetByTestId("members")).ToBeVisibleAsync();
    }

    [When(@"^the user opens the form of ""([^""]+)"" and adds the member ""([^""]+)""$")]
    public async Task AddsMember(string set, string member)
    {
        var page = await OpenEditAsync(set);
        await Support.SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Res_Form_MemberName")), member);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_AddMember") }).ClickAsync();
        await Expect(page.GetByTestId("members").GetByRole(AriaRole.Link, new() { Name = member, Exact = true })).ToBeVisibleAsync();
    }

    [When(@"^the user opens the form for a new resource$")]
    public async Task OpensNewResource()
    {
        await EnsureCatalogAsync();
        await driver.ActAsync();
        await driver.GotoAsync("/resources/new");
    }

    [Then(@"^the kind offers only ""single resource"" and ""set""$")]
    public async Task KindOptions()
    {
        var page = await driver.PageAsync();
        await page.GetByTestId("kind").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveTextAsync([driver.Text("Res_Kind_Single"), driver.Text("Res_Kind_Set")]);
    }

    [Then(@"^""([^""]+)"" lists (\d+) members and has (\d+) instances$")]
    public async Task ListsMembers(string set, int members, int instances)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("members").GetByRole(AriaRole.Link)).ToHaveCountAsync(members);
        await using var db = await driver.DbAsync();
        Assert.Equal(instances, db.Resources.Single(r => r.Name == set).Instances);
    }

    [Then(@"^only name, description and the set ""([^""]+)"" are shown$")]
    public async Task MemberFormFields(string set)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("name")).ToBeVisibleAsync();
        await Expect(page.GetByLabel(driver.Text("Res_Form_Description"))).ToBeVisibleAsync();
        await Expect(page.GetByLabel(driver.Text("Res_Form_Set"), new() { Exact = true })).ToHaveValueAsync(set);
        await Expect(page.GetByTestId("group")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("booking-fields")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_AddOption") })).ToHaveCountAsync(0);
        await Expect(page.GetByLabel(driver.Text("Res_Form_SlotMinutes"), new() { Exact = true })).ToHaveCountAsync(0);
    }
}
