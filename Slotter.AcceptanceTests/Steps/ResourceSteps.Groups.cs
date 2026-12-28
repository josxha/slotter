using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using Slotter.OpeningHours;
using Slotter.Time;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Resource and group forms: settings that resources take from their group or override.</summary>
public sealed partial class ResourceSteps
{
    [Given(@"^group ""([^""]+)"" with price (\d+\.\d\d) per hour$")]
    public Task GroupWithPrice(string group, decimal price) =>
        SaveGroupAsync(group, g => (g.Defaults.Price, g.Defaults.PriceUnit) = (price, PriceUnit.Hour));

    [Given(@"^group ""([^""]+)"" with default schedule ""Lab""$")]
    public Task GroupWithLab(string group) => SaveGroupAsync(group, _ => { });

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" with default schedule ""Lab""$")]
    public async Task InGroupWithLab(string name, string group)
    {
        await driver.CreateResourceInGroupAsync(name, await SaveGroupAsync(group, _ => { }));
        driver.Subject = name;
    }

    [Given(@"^""([^""]+)"" overrides the price with (\d+\.\d\d) per hour in group ""([^""]+)"" with price (\d+\.\d\d) per hour$")]
    public async Task OverridesPrice(string name, decimal own, string group, decimal groupPrice)
    {
        var id = await SaveGroupAsync(group, g => (g.Defaults.Price, g.Defaults.PriceUnit) = (groupPrice, PriceUnit.Hour));
        await driver.CreateResourceInGroupAsync(name, id, r => (r.Price, r.PriceUnit) = (own, PriceUnit.Hour));
        driver.Subject = name;
    }

    [When(@"^the user opens `/resource-groups/new`$")]
    public async Task OpensNewGroup()
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/resource-groups/new");
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [When(@"^the user opens `/resources/new` and selects the group ""([^""]+)""$")]
    public async Task OpensNewWithGroup(string group)
    {
        await OpensNew();
        var page = await driver.PageAsync();
        await page.GetByTestId("group").ClickAsync();
        await page.Locator(".mud-popover-open").GetByText(group, new() { Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("group-value").First).ToBeVisibleAsync();
    }

    [When(@"^the user turns on ""([^""]+)"" for ""([^""]+)"", selects the default schedule ""(\w+)"" and saves$")]
    public async Task OverridesHoursInForm(string toggle, string name, string schedule)
    {
        await driver.CreateScheduleAsync(new OpeningHoursSchedule { Name = schedule });
        var page = await OpenEditAsync(name);
        var control = page.GetByLabel(toggle, new() { Exact = true });
        await control.CheckAsync();
        await Expect(control).ToBeCheckedAsync();
        await SelectScheduleAsync(page, schedule);
        await SaveSuccessfullyAsync(page);
    }

    [When(@"^the user turns off ""([^""]+)"" and saves$")]
    public async Task TurnsOff(string toggle)
    {
        var page = await OpenEditAsync(driver.Subject!);
        var control = page.GetByLabel(toggle, new() { Exact = true });
        await control.UncheckAsync();
        await Expect(control).Not.ToBeCheckedAsync();
        await SaveSuccessfullyAsync(page);
    }

    /// <summary>"3D printing" holds "Prusa MK4", which takes the opening hours from the group, and "Bambu X1", which overrides them with "Lab".</summary>
    [When(@"^the user opens ""([^""]+)"", selects the default schedule ""(\w+)"" and saves$")]
    public async Task SetsGroupHours(string group, string schedule)
    {
        var id = await SaveGroupAsync(group, _ => { });
        var lab = await driver.ScheduleAsync();
        await driver.CreateResourceInGroupAsync("Prusa MK4", id);
        await driver.CreateResourceInGroupAsync("Bambu X1", id, r => r.DefaultScheduleId = lab);
        await driver.CreateScheduleAsync(new OpeningHoursSchedule { Name = schedule });
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/resource-groups/{id}");
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"), new() { Exact = true })).ToHaveValueAsync(group);
        await SelectScheduleAsync(page, schedule);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resource-groups$"));
    }

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" without booking horizon$")]
    public async Task InGroupWithoutHorizon(string name, string group)
    {
        await driver.CreateResourceInGroupAsync(name, await SaveGroupAsync(group, g => g.Defaults.BookingHorizonMinutes = null));
        driver.Subject = name;
    }

    [When(@"^the user turns on ""([^""]+)"" for ""([^""]+)"", enters (\d+) days and saves$")]
    public async Task OverridesHorizonInForm(string toggle, string name, int days)
    {
        var page = await OpenEditAsync(name);
        var control = page.GetByLabel(toggle, new() { Exact = true });
        await control.CheckAsync();
        await Expect(control).ToBeCheckedAsync();
        await EnterDaysAsync(page, "booking horizon", days);
        await SaveSuccessfullyAsync(page);
    }

    [When(@"^the user opens ""([^""]+)"", enters the booking horizon (\d+) days and saves$")]
    public async Task SetsGroupHorizon(string group, int days)
    {
        var id = await SaveGroupAsync(group, _ => { });
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/resource-groups/{id}");
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"), new() { Exact = true })).ToHaveValueAsync(group);
        await EnterDaysAsync(page, "booking horizon", days);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resource-groups$"));
    }

    [Then(@"^the group ""([^""]+)"" has the booking horizon (\d+) minutes$")]
    public async Task GroupHasHorizon(string group, int minutes)
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(minutes, (await db.ResourceGroups.SingleAsync(g => g.Name == group)).Defaults.BookingHorizonMinutes);
    }

    private async Task EnterDaysAsync(IPage page, string field, int days)
    {
        await SlotterDriver.FillAsync(NumberField(page, field), days.ToString(driver.Culture));
        await UnitField(page, field).ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = UnitText(TimeUnit.Days), Exact = true }).ClickAsync();
        await Expect(UnitField(page, field)).ToHaveValueAsync(UnitText(TimeUnit.Days));
    }

    [Then(@"^the form shows ""(\w+)"" without a schedule input$")]
    public async Task ShowsGroupSchedule(string schedule)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("group-value")
            .Filter(new() { HasText = driver.Text("Res_Form_GroupValue", driver.Text("Res_Form_DefaultSchedule"), schedule) })).ToHaveCountAsync(1);
        await Expect(page.GetByLabel(driver.Text("Res_Form_DefaultSchedule"), new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" uses ""(\w+)"" as default schedule$")]
    public async Task UsesSchedule(string name, string schedule)
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(driver.Schedule(schedule), (await db.Resources.SingleAsync(r => r.Name == name)).DefaultScheduleId);
    }

    [Then(@"^every resource of ""([^""]+)"" without an opening hours override uses ""(\w+)""$")]
    public async Task GroupResourcesUse(string group, string schedule)
    {
        await using var db = await driver.DbAsync();
        var resources = await db.Resources.Where(r => r.Group!.Name == group).ToListAsync();
        var inheriting = resources.Where(r => !r.IsOwn(ResourceOverrides.OpeningHours)).ToList();
        Assert.NotEmpty(inheriting);
        Assert.All(inheriting, r => Assert.Equal(driver.Schedule(schedule), r.DefaultScheduleId));
        Assert.All(resources.Except(inheriting), r => Assert.Equal(driver.Schedule("Lab"), r.DefaultScheduleId));
    }

    private async Task SelectScheduleAsync(IPage page, string schedule)
    {
        var select = page.GetByLabel(driver.Text("Res_Form_DefaultSchedule"), new() { Exact = true });
        await select.ClickAsync();
        await page.Locator(".mud-popover-open").GetByText(schedule, new() { Exact = true }).ClickAsync();
        await Expect(select).ToHaveValueAsync(schedule);
    }

    /// <summary>Saves group <paramref name="name"/> with default schedule "Lab" after <paramref name="change"/>; returns its id.</summary>
    private async Task<int> SaveGroupAsync(string name, Action<ResourceGroup> change)
    {
        var id = await driver.GroupAsync(name);
        var group = (await driver.WithAsync<ResourceGroupService, ResourceGroup?>(s => s.GetAsync(id)))!;
        change(group);
        var result = await driver.WithAsync<ResourceGroupService, ResourceResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), group));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }
}
