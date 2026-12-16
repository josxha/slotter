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
        try
        {
            if (scenario.TestError is not null)
            {
                // Example values keep the traces of a scenario outline apart.
                var arguments = scenario.ScenarioInfo.Arguments.Values.Cast<object?>().Select(a => a?.ToString());
                await driver.SaveTraceAsync(string.Join(" ", [scenario.ScenarioInfo.Title, ..arguments]));
            }
        }
        finally
        {
            await driver.StopAsync();
        }
    }
}
