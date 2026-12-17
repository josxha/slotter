using Microsoft.Playwright;
using Reqnroll;

namespace Slotter.AcceptanceTests.Support;

[Binding]
public sealed class Hooks(FeatureContext feature, ScenarioContext scenario, SlotterDriver driver)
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

    /// <summary>
    /// A listed scenario must run; a scenario whose steps all have bindings must be listed, so new coverage shows in review.
    /// See <see cref="Coverage"/>.
    /// </summary>
    [AfterScenario(Order = 0)]
    public void CheckCoverage()
    {
        var name = Coverage.Name(feature.FeatureInfo, scenario.ScenarioInfo);
        var listed = Coverage.Listed.Contains(name);
        var undefined = scenario.ScenarioExecutionStatus is ScenarioExecutionStatus.UndefinedStep or ScenarioExecutionStatus.StepDefinitionPending;
        if (listed && undefined)
        {
            throw new InvalidOperationException(
                $"\"{name}\" is in {Coverage.FileName} but has steps without binding; a spec change may have reworded a step.");
        }

        if (!listed && scenario.ScenarioExecutionStatus == ScenarioExecutionStatus.OK)
        {
            throw new InvalidOperationException(
                $"\"{name}\" has bindings for all steps but is not in {Coverage.FileName}. Check that the bindings test what the scenario says, then add it.");
        }
    }

    [AfterScenario(Order = 10)]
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
