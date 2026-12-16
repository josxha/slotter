using Microsoft.Playwright;
using Reqnroll;

namespace Slotter.AcceptanceTests.Support;

[Binding]
public sealed class Hooks(ScenarioContext scenario, SlotterDriver driver)
{
    /// <summary>Path of a Chromium-based browser to use instead of the one installed by Playwright.</summary>
    public const string BrowserVariable = "SLOTTER_TEST_BROWSER";

    private static IPlaywright? _playwright;

    [BeforeTestRun]
    public static async Task StartBrowserAsync()
    {
        _playwright = await Playwright.CreateAsync();
        var path = Environment.GetEnvironmentVariable(BrowserVariable);
        SlotterDriver.Browser = await _playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = string.IsNullOrWhiteSpace(path) ? null : path,
            Headless = Environment.GetEnvironmentVariable("HEADED") != "1",
        });
    }

    [AfterTestRun]
    public static async Task StopBrowserAsync()
    {
        await SlotterDriver.Browser.DisposeAsync();
        _playwright?.Dispose();
    }

    [AfterScenario]
    public async Task StopAsync()
    {
        if (scenario.TestError is not null)
        {
            await driver.SaveTraceAsync(scenario.ScenarioInfo.Title);
        }

        await driver.StopAsync();
    }
}
