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
    public Task VisitorRegisters(string email) => RegisterAsync(email);

    /// <summary>Registers and ticks the checkboxes the step names; the others stay unticked.</summary>
    [When(@"^a visitor registers ""([^""]+)"" with a valid password(, accepts the terms of use and confirms the privacy policy| and accepts the terms of use| without accepting the terms of use| without confirming the privacy policy)$")]
    public Task VisitorRegistersWithConfirmations(string email, string confirmations) =>
        RegisterAsync(email, confirmations.Contains("accepts the terms", StringComparison.Ordinal),
            confirmations.Contains("confirms the privacy", StringComparison.Ordinal));

    private async Task RegisterAsync(string email, bool acceptTerms = false, bool confirmPrivacyPolicy = false)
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
        if (acceptTerms)
        {
            await page.GetByTestId("accept-terms").CheckAsync();
        }

        if (confirmPrivacyPolicy)
        {
            await page.GetByTestId("confirm-privacy-policy").CheckAsync();
        }

        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Register_Submit") }).ClickAsync();
    }

    private FormOutcome? _posted;

    /// <summary>Posts the registration form with the clock moved back, then forgets the emails it sent.</summary>
    [Given(@"^a visitor registered ""([^""]+)"" (\d+) minutes? ago$")]
    public async Task VisitorRegisteredAgo(string email, int minutes)
    {
        await driver.Server.AtAsync(driver.Server.Today.AddHours(9).AddMinutes(-minutes), async () =>
        {
            using var client = new AccountClient(driver);
            await client.PostAsync("/account/register", "register", new()
            {
                ["Input.Email"] = email,
                ["Input.Password"] = SlotterDriver.Password,
                ["Input.ConfirmPassword"] = SlotterDriver.Password,
            });
        });
        Assert.NotEmpty(driver.Server.Emails.Sent);
        driver.Server.Emails.Sent.Clear();
    }

    [Then(@"^no account is created, the confirmation page is shown and ""([^""]+)"" gets no email$")]
    public async Task NoAccountNoAttemptEmail(string email)
    {
        await ExpectConfirmationPageAsync();
        Assert.Equal(email.Split('@')[0], (await FindByEmailAsync(email))?.UserName);
        Assert.Empty(driver.Server.Emails.Sent);
    }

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

    [Then(@"^no account ""([^""]+)"" exists and the checkbox shows an error$")]
    [Scope(Feature = "local-accounts")]
    public async Task NoAccountCheckboxError(string email)
    {
        var page = await driver.PageAsync();
        var error = page.GetByText(driver.Text("Legal_AcceptTerms_Required"), new() { Exact = true })
            .Or(page.GetByText(driver.Text("Legal_ConfirmPrivacyPolicy_Required"), new() { Exact = true }));
        await Expect(page).ToHaveURLAsync(new Regex(@"/account/register(\?.*)?$"));
        await Expect(error).ToBeVisibleAsync();
        Assert.Null(await FindByEmailAsync(email));
    }

    [Then(@"^an account ""([^""]+)"" exists (with the time of acceptance|with the times of acceptance and confirmation|without a time of acceptance or confirmation)$")]
    public async Task AccountWithConfirmationTimes(string email, string times)
    {
        await ExpectConfirmationPageAsync();
        var user = await FindByEmailAsync(email);
        Assert.NotNull(user);
        var now = driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        Assert.Equal(times.StartsWith("with the time", StringComparison.Ordinal) ? now : null, user.TermsAcceptedAt);
        Assert.Equal(times.EndsWith("and confirmation", StringComparison.Ordinal) ? now : null, user.PrivacyPolicyConfirmedAt);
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
