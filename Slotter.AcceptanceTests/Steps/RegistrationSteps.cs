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

    [When(@"^a visitor registers ""([^""]+)""(?: with a valid password)?$")]
    public async Task VisitorRegisters(string email)
    {
        var page = await driver.GotoAsync("/account/register");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Field_Email"), new() { Exact = true }), email);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Field_Password"), new() { Exact = true }), SlotterDriver.Password);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Field_ConfirmPassword"), new() { Exact = true }), SlotterDriver.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Register_Submit") }).ClickAsync();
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
