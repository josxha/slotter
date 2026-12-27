using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Email;
using Slotter.Tests.Web;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Branding settings (<c>App:Name</c>, <c>App:Logo</c>, <c>App:Favicon</c>) used by several capabilities: image files are written to a
/// folder of the scenario and configured before the app starts.
/// </summary>
[Binding]
public sealed class BrandingSettingsSteps(SlotterDriver driver) : IDisposable
{
    /// <summary>A valid 1×1 PNG, so the browser can decode it.</summary>
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "slotter-branding-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string File(string name)
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, name);
        System.IO.File.WriteAllBytes(path, Png);
        return path;
    }

    [Given(@"^`App:Name` is ""([^""]+)""$")]
    public void AppName(string name) => driver.Configure("App:Name", name);

    /// <summary><c>appsettings.json</c> does not set these either, so the app uses its defaults.</summary>
    [Given(@"^`App:(?:Name|Logo|Favicon)` is not set$")]
    public void NotSet()
    {
    }

    [Given(@"^the setting `(App:Logo|App:Favicon)` is a PNG file$")]
    public void PngFile(string key) => driver.Configure(key, File(key.Split(':')[1].ToLowerInvariant() + ".png"));

    [Given(@"^the setting `(App:Logo|App:Favicon)` names a file that does not exist$")]
    public void MissingFile(string key) => driver.Configure(key, Path.Combine(_folder, "missing.png"));

    [Given(@"^the setting `(App:Logo|App:Favicon)` names a GIF file$")]
    public void GifFile(string key) => driver.Configure(key, File("image.gif"));
}

/// <summary>Logo, tab icon, primary colour, white labelling and their startup checks (app-layout).</summary>
[Binding]
[Scope(Feature = "app-layout")]
public sealed class BrandingSteps(SlotterDriver driver)
{
    private Exception? _startup;

    private async Task<ILocator> HeaderLogoAsync() => (await driver.PageAsync()).Locator(".mud-appbar img");

    [Then(@"^the page header shows the configured logo$")]
    public async Task ConfiguredLogo()
    {
        var logo = await HeaderLogoAsync();
        await Expect(logo).ToHaveAttributeAsync("src", new Regex(@"^branding/logo\?v=[0-9a-f]{8}$"));
        await Expect(logo).ToHaveJSPropertyAsync("naturalWidth", 1);
    }

    [Then(@"^the page header shows the Slotter logo$")]
    public async Task SlotterLogo() => await Expect(await HeaderLogoAsync()).ToHaveAttributeAsync("src", "images/logo.png");

    [Then(@"^the page header shows ""([^""]+)""$")]
    public async Task HeaderShows(string text) =>
        await Expect((await driver.PageAsync()).Locator(".mud-appbar").GetByText(text, new() { Exact = true })).ToBeVisibleAsync();

    [Then(@"^the page header does not show ""([^""]+)""$")]
    public async Task HeaderDoesNotShow(string text)
    {
        // Wait for the rendered header, so the negative check cannot pass on an empty page.
        await Expect(await HeaderLogoAsync()).ToBeVisibleAsync();
        await Expect((await driver.PageAsync()).Locator(".mud-appbar")).Not.ToContainTextAsync(text);
    }

    [Then(@"^the link to the home page is announced as ""([^""]+)""$")]
    public async Task HomeLinkName(string name) =>
        await Expect((await driver.PageAsync()).Locator(".mud-appbar").GetByRole(AriaRole.Link, new() { Name = name, Exact = true })).ToBeVisibleAsync();

    [Then(@"^the browser tab icon is the configured icon$")]
    public async Task ConfiguredIcon()
    {
        var page = await driver.PageAsync();
        var href = await page.Locator("link[rel=icon]").GetAttributeAsync("href");
        Assert.Matches(@"^branding/favicon\?v=[0-9a-f]{8}$", href);
        var response = await page.APIRequest.GetAsync(new Uri(new Uri(page.Url), "/" + href).AbsoluteUri); // relative to <base href="/">
        Assert.Equal(200, response.Status);
        Assert.Equal("image/png", response.Headers["content-type"]);
    }

    [Then(@"^the browser tab icon is the Slotter icon$")]
    public async Task SlotterIcon() => await Expect((await driver.PageAsync()).Locator("link[rel=icon]")).ToHaveAttributeAsync("href", "favicon.png");

    [Then(@"^the ""([^""]+)"" button has the colour `#([0-9A-Fa-f]{6})`$")]
    public async Task ButtonColour(string label, string hex)
    {
        var button = (await driver.PageAsync()).GetByRole(AriaRole.Link, new() { Name = label })
            .Or((await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = label })).First;
        await Expect(button).ToHaveCSSAsync("background-color", Rgb(hex));
    }

    [Then(@"^the action button of the confirmation email to ""([^""]+)"" has the colour `(#[0-9A-Fa-f]{6})`$")]
    public void EmailButtonColour(string email, string hex)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == email && m.Type == EmailTypes.ConfirmEmail);
        Assert.Contains($"background:{hex.ToUpperInvariant()};", mail.HtmlBody);
    }

    [Then(@"^the page shows ""([^""]+)""$")]
    public async Task PageShows(string text) => await Expect((await driver.PageAsync()).GetByText(text, new() { Exact = true }).First).ToBeVisibleAsync();

    [Then(@"^the page does not show ""([^""]+)""$")]
    public async Task PageDoesNotShow(string text)
    {
        var page = await driver.PageAsync();
        await Expect(page.Locator(".mud-main-content")).ToContainTextAsync(new Regex(@"\w"));
        Assert.DoesNotContain(text, await page.Locator("body").InnerTextAsync());
    }

    [When(@"^the application starts$")]
    public void Starts()
    {
        using var app = new SlotterWebFactory(driver.Settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^startup fails with a message naming `([\w:]+)`$")]
    public void StartupFails(string key)
    {
        Assert.NotNull(_startup);
        Assert.Contains(key, _startup.ToString());
    }

    private static string Rgb(string hex) =>
        $"rgb({Convert.ToInt32(hex[..2], 16)}, {Convert.ToInt32(hex[2..4], 16)}, {Convert.ToInt32(hex[4..], 16)})";
}
