using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Announcements;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Announcement pages and the announcements on the home page.</summary>
[Binding]
[Scope(Feature = "announcements-ui")]
public sealed class AnnouncementSteps(SlotterDriver driver)
{
    private string? _title;
    private string[] _lines = [];

    [Given(@"^an announcement visible until yesterday$")]
    public async Task Expired()
    {
        _title = "Old notice";
        var today = DateOnly.FromDateTime(driver.Server.Today);
        await driver.Server.AtAsync(driver.Server.Today.AddDays(-3).AddHours(9), () => driver.CreateAnnouncementAsync(new Announcement
        {
            Title = _title, Text = "Text", VisibleFrom = today.AddDays(-3), VisibleUntil = today.AddDays(-1),
        }));
    }

    [Given(@"^an announcement for everyone with text ""([^""]+)"" and ""([^""]+)"" on two lines$")]
    public async Task TwoLines(string first, string second)
    {
        _title = "Notice";
        _lines = [first, second];
        await driver.CreateAnnouncementAsync(new Announcement { Title = _title, Text = $"{first}\n{second}", Audience = AnnouncementAudience.Everyone });
    }

    [When(@"^an authorized user saves ""([^""]+)"" for everyone$")]
    public async Task Save(string title)
    {
        await driver.EnsureUserAsync("authorized", [.. Slotter.Authorization.Permissions.All]);
        await driver.SignInAsync("authorized");
        var page = await driver.GotoAsync("/announcements/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Ann_Form_Title")), title);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Ann_Form_Text")), "The lab is closed on Friday.");
        await page.GetByRole(AriaRole.Radio, new() { NameRegex = new Regex("^" + Regex.Escape(driver.Text("Ann_Audience_Everyone"))) }).First.CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Ann_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Ann_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the announcement is listed as expired$")]
    public async Task ListedExpired() =>
        await Expect(Row(await driver.PageAsync(), _title!)).ToContainTextAsync(driver.Text("Ann_Expired"));

    [Then(@"^the list shows ""([^""]+)"" with audience ""([^""]+)""$")]
    public async Task ListShows(string title, string audience)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/announcements$"));
        await Expect(Row(page, title).Locator($"td[data-label='{driver.Text("Ann_Col_Audience")}']")).ToHaveTextAsync(audience);
    }

    [Then(@"^the announcement is shown with both lines$")]
    public async Task BothLines()
    {
        var page = await driver.PageAsync();
        var shown = page.GetByText(new Regex(Regex.Escape(_lines[0])));
        await Expect(shown).ToHaveTextAsync(new Regex(string.Join(@"\s*\n\s*", _lines.Select(Regex.Escape))), new() { UseInnerText = true });
    }

    private static ILocator Row(IPage page, string title) => page.Locator("tbody tr").Filter(new() { HasText = title });
}
