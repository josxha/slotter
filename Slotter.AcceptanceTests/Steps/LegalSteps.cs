using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Tests.Web;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Legal document settings (<c>Legal:*</c>) used by several capabilities: Markdown files are written to a folder of the scenario and
/// configured before the app starts.
/// </summary>
[Binding]
public sealed class LegalSettingsSteps(SlotterDriver driver) : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "slotter-legal-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>Writes <paramref name="markdown"/> to a new file of the scenario; its full path.</summary>
    public string File(string name, string markdown)
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, name);
        System.IO.File.WriteAllText(path, markdown);
        return path;
    }

    [Given(@"^no `Legal` setting is set$")]
    public void NoLegalSetting()
    {
        // The test server has no Legal settings unless a step sets them.
    }

    [Given(@"^terms of use are configured$")]
    public void TermsOfUse() => driver.Configure("Legal:TermsOfUse:File", File("terms.md", "# Terms of use\n\nUse the lab with care."));

    [Given(@"^the privacy policy is a file$")]
    public void PrivacyPolicyFile() => PrivacyPolicyFile("Privacy policy");

    /// <summary>Only a default file, so a German page falls back to it.</summary>
    [Given(@"^the privacy policy is a file with heading ""([^""]+)""(?: and has no German file)?$")]
    public void PrivacyPolicyFile(string heading) =>
        driver.Configure("Legal:PrivacyPolicy:File", File("privacy.md", $"# {heading}\n\nWhat we store."));

    [Given(@"^the terms of use have a file and a German file with heading ""([^""]+)""$")]
    public void GermanTermsOfUse(string heading)
    {
        driver.Configure("Legal:TermsOfUse:File", File("terms.md", "# Terms of use"));
        driver.Configure("Legal:TermsOfUse:Files:de", File("terms.de.md", $"# {heading}"));
    }

    [Given(@"^the privacy policy file contains `([^`]+)`$")]
    public void PrivacyPolicyContains(string text) =>
        driver.Configure("Legal:PrivacyPolicy:File", File("privacy.md", $"# Privacy policy\n\n{text}\n"));

    [Given(@"^the privacy policy file contains a link ""([^""]+)"" to `([^`]+)`$")]
    public void PrivacyPolicyLink(string text, string url) =>
        driver.Configure("Legal:PrivacyPolicy:File", File("privacy.md", $"# Privacy policy\n\n[{text}]({url})\n"));
}

/// <summary>Legal document pages, links and startup checks (legal-documents).</summary>
[Binding]
[Scope(Feature = "legal-documents")]
public sealed class LegalDocumentsSteps(SlotterDriver driver, LegalSettingsSteps legal)
{
    private readonly Dictionary<string, string> _settings = [];
    private Exception? _startup;

    [Given(@"^`Legal:TermsOfUse:Url` and `Legal:TermsOfUse:File` are both set$")]
    public void UrlAndFile()
    {
        _settings["Legal:TermsOfUse:Url"] = "https://example.org/terms";
        _settings["Legal:TermsOfUse:File"] = legal.File("terms.md", "# Terms of use");
    }

    [Given(@"^`(Legal:[\w:]+)` is `([^`]+)`$")]
    public void StartupSetting(string key, string value) => _settings[key] = value;

    [When(@"^the application starts$")]
    public void Starts()
    {
        using var app = new SlotterWebFactory(_settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^startup fails with a message naming `([\w:]+)`$")]
    public void StartupFails(string key)
    {
        Assert.NotNull(_startup);
        Assert.Contains(key, _startup.ToString());
    }

    [Then(@"^the page shows ""([^""]+)""$")]
    public async Task DocumentShows(string heading)
    {
        var document = (await driver.PageAsync()).GetByTestId("legal-document");
        await Expect(document.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the not-found page is shown$")]
    public async Task NotFound()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = driver.Text("NotFound_Title"), Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByTestId("legal-document")).ToHaveCountAsync(0);
    }

    [Then(@"^the page shows the text `([^`]+)` and runs no script$")]
    public async Task ShowsTextWithoutScript(string text)
    {
        var document = (await driver.PageAsync()).GetByTestId("legal-document");
        await Expect(document).ToContainTextAsync(text);
        await Expect(document.Locator("script")).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" is shown as plain text without link$")]
    public async Task PlainText(string text)
    {
        var document = (await driver.PageAsync()).GetByTestId("legal-document");
        await Expect(document.GetByText(text, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(document.Locator("a")).ToHaveCountAsync(0);
    }

    [Then(@"^the page links ""Legal notice"" to `([^`]+)` and ""Privacy policy"" to `([^`]+)` but has no ""Terms of use"" link$")]
    public async Task LinksOnPage(string legalNotice, string privacyPolicy)
    {
        var links = (await driver.PageAsync()).GetByTestId("legal-links");
        await ExpectLinkAsync(links, "Legal_LegalNotice", legalNotice);
        await ExpectLinkAsync(links, "Legal_PrivacyPolicy", privacyPolicy);
        await Expect(links.GetByRole(AriaRole.Link, new() { Name = driver.Text("Legal_TermsOfUse"), Exact = true })).ToHaveCountAsync(0);
    }

    [Then(@"^the page has no ""Legal notice"", ""Privacy policy"" or ""Terms of use"" link$")]
    public async Task NoLinks()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Login_Submit") })).ToBeVisibleAsync();
        await Expect(page.GetByTestId("legal-links")).ToHaveCountAsync(0);
        foreach (var key in new[] { "Legal_LegalNotice", "Legal_PrivacyPolicy", "Legal_TermsOfUse" })
        {
            await Expect(page.Locator("main").GetByRole(AriaRole.Link, new() { Name = driver.Text(key), Exact = true })).ToHaveCountAsync(0);
        }
    }

    [Then(@"^the page has no terms of use checkbox and no privacy policy checkbox$")]
    public async Task NoCheckboxes()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Register_Submit") })).ToBeVisibleAsync();
        await Expect(page.GetByTestId("accept-terms")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("confirm-privacy-policy")).ToHaveCountAsync(0);
    }

    /// <summary>The link named after <paramref name="key"/> leads to <paramref name="target"/>; a path is resolved against the app.</summary>
    private async Task ExpectLinkAsync(ILocator links, string key, string target)
    {
        var link = links.GetByRole(AriaRole.Link, new() { Name = driver.Text(key), Exact = true });
        await Expect(link).ToBeVisibleAsync();
        var expected = target.StartsWith('/') ? new Uri(new Uri(driver.Server.BaseUrl), target).ToString() : target;
        Assert.Equal(expected, await link.EvaluateAsync<string>("a => a.href"));
    }
}
