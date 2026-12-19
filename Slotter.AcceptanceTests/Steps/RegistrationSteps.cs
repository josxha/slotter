using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Data;
using Slotter.Email;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Self-registration of local accounts (local-accounts).</summary>
[Binding]
public sealed class RegistrationSteps(SlotterDriver driver)
{
    /// <summary>Account "ben" with the given email, created through Identity.</summary>
    [Given(@"^an account with email ""([^""]+)""$")]
    public async Task AccountWithEmail(string email)
    {
        var userName = email.Split('@')[0];
        await driver.CreateUserAsync(userName, [], act: false);
        await driver.UpdateUserAsync(userName, user => user.Email = email);
    }

    /// <summary>
    /// Fills the registration form in the browser. If the page leads elsewhere (registration turned off), posts the form directly,
    /// as a client could, with the antiforgery token of the sign-in page.
    /// </summary>
    [When(@"^a visitor registers ""([^""]+)""(?: with a valid password)?$")]
    public async Task VisitorRegisters(string email)
    {
        var page = await driver.GotoAsync("/account/register");
        if (!page.Url.Contains("/account/register", StringComparison.Ordinal))
        {
            using var client = new AccountClient(driver);
            _posted = await client.PostAsync("/account/register", "register", new()
            {
                ["Input.Email"] = email,
                ["Input.Password"] = SlotterDriver.Password,
                ["Input.ConfirmPassword"] = SlotterDriver.Password,
            }, "/account/login");
            return;
        }

        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Field_Email"), new() { Exact = true }), email);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Field_Password"), new() { Exact = true }), SlotterDriver.Password);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Field_ConfirmPassword"), new() { Exact = true }), SlotterDriver.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Register_Submit") }).ClickAsync();
    }

    private FormOutcome? _posted;

    [Then(@"^no account ""([^""]+)"" exists and no email is sent$")]
    public async Task NoAccountNoEmail(string email)
    {
        Assert.Equal(System.Net.HttpStatusCode.Redirect, _posted?.Status);
        Assert.Null(await FindByEmailAsync(email));
        Assert.Empty(driver.Server.Emails.Sent);
    }

    [Then(@"^the page links to password reset but not to registration or resending the confirmation email$")]
    public async Task OnlyPasswordResetLink()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = driver.Text("Login_ForgotPassword") })).ToBeVisibleAsync();
        await Expect(page.Locator("main a[href*='account/register'], main a[href*='account/resend-email-confirmation']")).ToHaveCountAsync(0);
    }

    [Then(@"^an account ""([^""]+)"" exists, a confirmation email is sent and the confirmation page is shown$")]
    public async Task AccountExistsConfirmationSent(string email)
    {
        await ExpectConfirmationPageAsync();
        Assert.Equal(email, (await FindByEmailAsync(email))?.UserName);
        Assert.Contains(driver.Server.Emails.Sent, mail => mail.Type == EmailTypes.ConfirmEmail && mail.To.Address == email);
    }

    [Then(@"^no account is created, the confirmation page is shown and ""([^""]+)"" gets an email about the attempt$")]
    public async Task NoAccountAttemptEmail(string email)
    {
        await ExpectConfirmationPageAsync();
        Assert.Equal(email.Split('@')[0], (await FindByEmailAsync(email))?.UserName);
        using (var scope = driver.Server.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.Null(await users.FindByNameAsync(email));
        }

        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address.Equals(email, StringComparison.OrdinalIgnoreCase));
        Assert.Equal((EmailTypes.RegistrationAttempt, email), (mail.Type, mail.To.Address));
    }

    private async Task ExpectConfirmationPageAsync()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/account/register-confirmation"));
        await Expect(page.GetByText(driver.Text("RegisterConfirmation_CheckEmail"))).ToBeVisibleAsync();
    }

    private async Task<ApplicationUser?> FindByEmailAsync(string email)
    {
        using var scope = driver.Server.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
    }
}
