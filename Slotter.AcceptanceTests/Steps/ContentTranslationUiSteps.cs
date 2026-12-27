using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Announcements;
using Slotter.Bookables;
using Slotter.Localization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Form language of the forms with translatable fields, shown with the resource and resource group forms and the copy of an
/// announcement. Data is arranged through the app's services; acting and checking go through the browser.
/// </summary>
[Binding]
[Scope(Feature = "content-translations-ui")]
public sealed class ContentTranslationUiSteps(SlotterDriver driver, NavigationSteps navigation)
{
    // Form path of each arranged item by name.
    private readonly Dictionary<string, string> _forms = new();

    private static Dictionary<string, ContentTranslation> German(string? name, string? description = null) =>
        new() { ["de"] = new ContentTranslation(name, description) };

    private ILocator Name(IPage page) => page.GetByTestId("name");

    private async Task SwitchToAsync(IPage page, string language)
    {
        await page.GetByTestId("form-language").ClickAsync();
        await page.Locator(".mud-popover-open").GetByText(driver.Text($"LanguageName_{SlotterDriver.CultureOf(language)}"), new() { Exact = true })
            .ClickAsync();
        // The fields of the other language replace the current ones after the switch; input before that would go to the old fields.
        if (SlotterDriver.CultureOf(language) != "en")
        {
            var culture = SlotterDriver.CultureOf(language);
            await Expect(page.Locator($"input[lang='{culture}'], textarea[lang='{culture}']").First).ToBeVisibleAsync();
        }
    }

    private async Task SaveAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
    }

    private async Task<IPage> OpenFormAsync(string name)
    {
        await navigation.AuthorizedUserOpens(_forms[name]);
        return await driver.PageAsync();
    }

    [Given(@"^the content language is (English|German)$")]
    public async Task ContentLanguage(string language)
    {
        driver.Configure("App:ContentLanguage", SlotterDriver.CultureOf(language));
        await driver.ScheduleAsync();
    }

    private async Task ResourceAsync(string name, Dictionary<string, ContentTranslation> translations, string? description = null)
    {
        var id = await driver.CreateResourceAsync(name, configure: r =>
        {
            r.Description = description;
            r.Translations = translations;
        });
        _forms[name] = $"/resources/{id}";
    }

    [Given(@"^the resource ""([^""]+)"" has no German name$")]
    public async Task ResourceWithoutGermanName(string name) => await ResourceAsync(name, []);

    [Given(@"^the resource ""([^""]+)"" has the German name ""([^""]+)""$")]
    public async Task ResourceWithGermanName(string name, string german) => await ResourceAsync(name, German(german));

    [Given(@"^the resource ""([^""]+)"" has the description ""([^""]+)"", the German name ""([^""]+)"" and no German description$")]
    public async Task ResourceWithDescription(string name, string description, string german) =>
        await ResourceAsync(name, German(german), description);

    [Given(@"^the resource group ""([^""]+)"" has no description and the German name ""([^""]+)""$")]
    public async Task GroupWithGermanName(string name, string german)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s =>
            s.SaveAsync(admin, new ResourceGroup { Name = name, Translations = German(german) }));
        Assert.True(result.Succeeded);
        _forms[name] = $"/resource-groups/{result.Id}";
    }

    [Given(@"^the announcement ""([^""]+)"" has the German title ""([^""]+)""$")]
    public async Task AnnouncementWithGermanTitle(string title, string german)
    {
        var id = await driver.CreateAnnouncementAsync(new Announcement
        {
            Title = title, Text = "Details follow.", Audience = AnnouncementAudience.Everyone, Translations = German(german),
        });
        _forms[title] = $"/announcements/new?copy={id}";
    }

    [When(@"^the user enters ""([^""]+)"" as name, switches the form language to German, enters ""([^""]+)"" as name and saves$")]
    public async Task EnterNames(string name, string german)
    {
        var page = await driver.PageAsync();
        await Name(page).FillAsync(name);
        // A new resource needs access; the step is about the names.
        await page.GetByLabel(driver.Text("Res_Form_AccessAll"), new() { Exact = true }).CheckAsync();
        await Expect(Name(page)).ToHaveValueAsync(name);
        await SwitchToAsync(page, "German");
        await Expect(Name(page)).ToHaveAttributeAsync("placeholder", name);
        await Name(page).FillAsync(german);
        await SaveAsync(page);
    }

    [When(@"^an authorized user opens the form of ""([^""]+)""$")]
    public async Task OpenForm(string name) => await OpenFormAsync(name);

    [When(@"^an authorized user opens the form of ""([^""]+)"" and switches the form language to German$")]
    public async Task OpenFormInGerman(string name) => await SwitchToAsync(await OpenFormAsync(name), "German");

    [When(@"^an authorized user opens the form of ""([^""]+)"", switches the form language to German, clears the name and saves$")]
    public async Task ClearGermanName(string name)
    {
        var page = await OpenFormAsync(name);
        await SwitchToAsync(page, "German");
        await Name(page).ClearAsync();
        await SaveAsync(page);
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [When(@"^an authorized user copies the announcement and switches the form language to German$")]
    public async Task CopyAnnouncement() => await SwitchToAsync(await OpenFormAsync(_forms.Keys.Single()), "German");

    [Then(@"^the form language is (English|German)$")]
    public async Task FormLanguageIs(string language)
    {
        var culture = SlotterDriver.CultureOf(language);
        await Expect((await driver.PageAsync()).GetByTestId("form-language"))
            .ToHaveValueAsync(driver.Text("FormLanguage_Content", driver.Text($"LanguageName_{culture}")));
    }

    /// <summary>Opens the form of the saved resource in German and checks the name there.</summary>
    private async Task GermanNameShownAsync(string name, string german)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resources$"));
        await page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
        await Expect(Name(page)).ToHaveValueAsync(name);
        await SwitchToAsync(page, "German");
        await Expect(Name(page)).ToHaveValueAsync(german);
    }

    [Then(@"^the resource ""([^""]+)"" has the German name ""([^""]+)""$")]
    public async Task HasGermanName(string name, string german) => await GermanNameShownAsync(name, german);

    [Then(@"^the resource ""([^""]+)"" has no German name$")]
    public async Task HasNoGermanName(string name) => await GermanNameShownAsync(name, "");

    [Then(@"^the name field is empty with the hint ""([^""]+)""$")]
    public async Task EmptyWithHint(string hint)
    {
        var page = await driver.PageAsync();
        await Expect(Name(page)).ToHaveValueAsync("");
        await Expect(Name(page)).ToHaveAttributeAsync("placeholder", hint);
        await Expect(page.GetByText(driver.Text("FormLanguage_Hint", hint), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^an error naming German is shown at the name$")]
    public async Task ErrorNamingGerman()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.FieldError(page, Name(page))).ToContainTextAsync(driver.Text("LanguageName_de"));
    }

    private ILocator Missing(IPage page) => page.GetByText(driver.Text("FormLanguage_Missing", driver.Text("LanguageName_de")), new() { Exact = true });

    [Then(@"^German is marked as having missing translations$")]
    public async Task GermanMissing() => await Expect(Missing(await driver.PageAsync())).ToBeVisibleAsync();

    [Then(@"^German is not marked as having missing translations$")]
    public async Task GermanNotMissing()
    {
        var page = await driver.PageAsync();
        await Expect(Name(page)).ToBeVisibleAsync();
        await Expect(Missing(page)).ToBeHiddenAsync();
    }

    [Then(@"^the title is ""([^""]+)""$")]
    public async Task TitleIs(string title) => await Expect((await driver.PageAsync()).GetByTestId("ann-title")).ToHaveValueAsync(title);
}
