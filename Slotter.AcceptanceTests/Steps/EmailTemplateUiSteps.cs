using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Email template list and edit page. Templates are arranged by <see cref="EmailTemplateSteps"/>.</summary>
[Binding]
[Scope(Feature = "email-templates-ui")]
public sealed class EmailTemplateUiSteps(SlotterDriver driver, NavigationSteps navigation, EmailTemplateSteps templates)
{
    private static ILocator Body(IPage page) => page.GetByTestId("email-body").Locator(".rz-html-editor-content");

    private static ILocator State(IPage page) => page.GetByTestId("email-state");

    private ILocator Subject(IPage page) => page.GetByLabel(driver.Text("EmailTemplates_Subject"), new() { Exact = true });

    /// <summary>Opens the edit page and waits until the editor has loaded.</summary>
    private async Task<IPage> OpenEditAsync(string path)
    {
        await navigation.AuthorizedUserOpens(path);
        var page = await driver.PageAsync();
        await Expect(Body(page)).ToBeVisibleAsync();
        return page;
    }

    [Then(@"^""([^""]+)"" shows (English|German) as customized and (English|German) as default$")]
    public async Task ListStates(string name, string customized, string standard)
    {
        var page = await driver.PageAsync();
        var row = page.GetByRole(AriaRole.Row).Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }) });
        string Chip(string language, string state) =>
            driver.Text("EmailTemplates_LanguageState", driver.Text($"EmailTemplates_Language_{EmailTemplateSteps.CultureOf(language)}"),
                driver.Text($"EmailTemplates_{state}"));
        await Expect(row).ToContainTextAsync(Chip(customized, "Customized"));
        await Expect(row).ToContainTextAsync(Chip(standard, "Default"));
    }

    [Then(@"^the subject field contains ""([^""]+)""$")]
    public async Task SubjectContains(string subject)
    {
        var page = await driver.PageAsync();
        await Expect(Subject(page)).ToHaveValueAsync(subject);
    }

    [When(@"^an authorized user changes the subject of `([^`]+)` to ""([^""]+)"" and saves$")]
    public async Task ChangesSubject(string path, string subject)
    {
        var page = await OpenEditAsync(path);
        await SlotterDriver.FillAsync(Subject(page), subject);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("EmailTemplates_Save"), Exact = true }).ClickAsync();
    }

    [Then(@"^the page shows a success message and the language is marked as customized$")]
    public async Task SavedAndCustomized()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.StatusMessages(page)).ToContainTextAsync(driver.Text("EmailTemplates_Saved"));
        await Expect(State(page)).ToHaveTextAsync(driver.Text("EmailTemplates_Customized"));
    }

    [When(@"^the user places the cursor at the end of the body and chooses `\{(\w+)\}`$")]
    public async Task InsertAtEnd(string placeholder)
    {
        var page = await driver.PageAsync();
        await Expect(Body(page)).ToBeVisibleAsync();
        await Body(page).ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.GetByTestId($"placeholder-{placeholder}").ClickAsync();
    }

    [Then(@"^the body ends with `([^`]+)`$")]
    public async Task BodyEndsWith(string text)
    {
        var page = await driver.PageAsync();
        await Expect(Body(page)).ToHaveTextAsync(new System.Text.RegularExpressions.Regex($"{System.Text.RegularExpressions.Regex.Escape(text)}\\s*$"));
    }

    [When(@"^the user types ""([^""]+)"" as body$")]
    public async Task TypesBody(string text)
    {
        var page = await driver.PageAsync();
        await Expect(Body(page)).ToBeVisibleAsync();
        await Body(page).ClickAsync();
        await page.Keyboard.PressAsync("Control+A");
        await page.Keyboard.TypeAsync(text);
    }

    [Then(@"^the preview shows ""([^""]+)"" followed by an example name$")]
    public async Task PreviewWithName(string text)
    {
        var page = await driver.PageAsync();
        var preview = page.FrameLocator("[data-testid='email-preview-body']").Locator("body");
        await Expect(preview).ToContainTextAsync($"{text} {driver.Text("EmailPlaceholder_RecipientName_Example")}");
    }

    [When(@"^an authorized user opens `([^`]+)` and resets it$")]
    public async Task OpensAndResets(string path)
    {
        var page = await OpenEditAsync(path);
        var reset = driver.Text("EmailTemplates_Reset");
        await page.GetByRole(AriaRole.Button, new() { Name = reset, Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = reset, Exact = true }).ClickAsync();
    }

    [Then(@"^the form shows the default English subject and the language is marked as default$")]
    public async Task DefaultShown()
    {
        var page = await driver.PageAsync();
        await Expect(State(page)).ToHaveTextAsync(driver.Text("EmailTemplates_Default"));
        var (type, _) = Assert.Single(templates.Saved.Keys);
        await Expect(Subject(page)).ToHaveValueAsync(SlotterDriver.TextIn("en", $"Email_{type}_Subject"));
    }

    [Given(@"^`Email:Enabled` is false$")]
    public void EmailDisabled() => driver.Configure("Email:Enabled", "false");

    [Then(@"^a hint states that email delivery is disabled$")]
    public async Task DisabledHint()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("email-disabled")).ToHaveTextAsync(driver.Text("EmailTemplates_EmailDisabled"));
    }
}
