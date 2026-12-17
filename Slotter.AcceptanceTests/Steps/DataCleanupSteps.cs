using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Data cleanup page. Records a step arranges without dates lie three years back, before every default cutoff. The page is opened by a
/// user with every permission unless a step names one.
/// </summary>
[Binding]
[Scope(Feature = "data-cleanup-ui")]
public sealed class DataCleanupSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";

    [Given(@"^bookings that ended (\d+) and (\d+) years ago$")]
    public async Task BookingsYearsAgo(int first, int second)
    {
        await driver.CreateResourceAsync(Laser);
        var actor = driver.Actor;
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources]);
        driver.Actor = actor;
        foreach (var years in new[] { first, second })
        {
            var day = Monday(driver.Server.Today.AddYears(-years));
            await driver.BookAsync("jdoe", Laser, day.AddHours(12), day.AddHours(13));
        }
    }

    [When(@"^the user sets the bookings cutoff to (\d+) months ago$")]
    public async Task SetCutoff(int months)
    {
        var page = await OpenAsync();
        // The default cutoff, a year back, counts both bookings.
        await ExpectCountAsync("Bookings", 2);
        var cutoff = Section(page, "Bookings").GetByLabel(driver.Text("DataCleanup_Cutoff"));
        await cutoff.FillAsync(driver.Server.Today.AddMonths(-months).ToString("d", driver.Culture));
        await cutoff.PressAsync("Tab");
    }

    [When(@"^the user runs the blocked times section with (\d+) affected records and confirms$")]
    public async Task RunAndConfirm(int count)
    {
        var dialog = await RunAsync(count);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("DataCleanup_Run"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    /// <summary>The dialog of the blocked times section with 4 affected records.</summary>
    [When(@"^the user cancels the dialog$")]
    public async Task Cancel()
    {
        var dialog = await RunAsync(4);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Cancel"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Then(@"^the section shows (\d+) affected booking$")]
    public async Task SectionShows(int count) => await ExpectCountAsync("Bookings", count);

    [Then(@"^the event log section is not shown$")]
    public async Task EventLogHidden()
    {
        var page = await driver.PageAsync();
        await driver.ExpectNoAccessDeniedAsync();
        await Expect(Section(page, "BlockedTimes")).ToBeVisibleAsync();
        await Expect(Section(page, "EventLog")).ToHaveCountAsync(0);
    }

    [Then(@"^a message ""(\d+) records cleaned up"" is shown and the count is 0$")]
    public async Task CleanedUp(int count)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("DataCleanup_Done", count), new() { Exact = true })).ToBeVisibleAsync();
        await ExpectCountAsync("BlockedTimes", 0);
    }

    [Then(@"^nothing is changed$")]
    public async Task NothingChanged()
    {
        await ExpectCountAsync("BlockedTimes", 4);
        await driver.GotoAsync("/data-cleanup");
        await ExpectCountAsync("BlockedTimes", 4);
    }

    private async Task<ILocator> RunAsync(int count)
    {
        await driver.CreateResourceAsync(Laser);
        var day = Monday(driver.Server.Today.AddYears(-3));
        for (var i = 0; i < count; i++)
        {
            await driver.CreateBlockedTimeAsync([Laser], day.AddDays(i).AddHours(8), day.AddDays(i).AddHours(10), $"Old {i + 1}");
        }

        var page = await OpenAsync();
        await ExpectCountAsync("BlockedTimes", count);
        await Section(page, "BlockedTimes").GetByRole(AriaRole.Button, new() { Name = driver.Text("DataCleanup_Run"), Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToBeVisibleAsync();
        return dialog;
    }

    private async Task ExpectCountAsync(string section, int count) =>
        await Expect(Section(await driver.PageAsync(), section)).ToContainTextAsync(driver.Text("DataCleanup_Affected", count));

    private ILocator Section(IPage page, string section) =>
        page.Locator(".mud-paper").Filter(new() { Has = page.GetByText(driver.Text($"DataCleanup_Section_{section}"), new() { Exact = true }) });

    private static DateTime Monday(DateTime day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    private async Task<IPage> OpenAsync()
    {
        await driver.ActAsync();
        return await driver.GotoAsync("/data-cleanup");
    }
}
