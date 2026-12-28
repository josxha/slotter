using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Data;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// User pages. Accounts a step names without arranging them ("ben") are created without permissions, "ben" with the email
/// ben@example.com. The user who acts holds every permission unless a step names one.
/// </summary>
[Binding]
[Scope(Feature = "user-management-ui")]
public sealed class UserSteps(SlotterDriver driver)
{
    private const string NewUser = "newuser";
    private const string Ben = "ben";

    [Given(@"^accounts ((?:""\w+""(?: \([^)]+\))?(?:, | and )?)+)$")]
    public async Task Accounts(string list)
    {
        foreach (Match account in Regex.Matches(list, @"""(\w+)""(?: \((\S+) (\S+)\))?"))
        {
            await AccountAsync(account.Groups[1].Value);
            if (account.Groups[2].Success)
            {
                await driver.SetNameAsync(account.Groups[1].Value, account.Groups[2].Value, account.Groups[3].Value);
            }
        }
    }

    [Given(@"^sending fails$")]
    public void SendingFails() => driver.Server.Emails.Succeed = false;

    [Given(@"^((?:""\w+"" (?:was last active )?(?:on \d{4}-\d{2}-\d{2}|never)(?:, | and )?)+)$")]
    public async Task LastActive(string list)
    {
        foreach (Match account in Regex.Matches(list, @"""(\w+)"" (?:was last active )?(?:on (\d{4}-\d{2}-\d{2})|never)"))
        {
            var userName = account.Groups[1].Value;
            await AccountAsync(userName);
            DateTime? at = account.Groups[2].Success ? DateTime.SpecifyKind(DateTime.Parse(account.Groups[2].Value), DateTimeKind.Utc).AddHours(12) : null;
            await driver.UpdateUserAsync(userName, user => user.LastActivityAt = at);
        }
    }

    [When(@"^the user fills user name and email, keeps ""Send invitation"" and saves$")]
    [When(@"^the user saves a new account$")]
    public async Task CreateAccount()
    {
        var page = await OpenAsync("/users/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("User_Field_UserName")), NewUser);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("User_Field_Email")), Email(NewUser));
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = driver.Text("User_Form_SendInvitation") })).ToBeCheckedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Form_Save"), Exact = true }).ClickAsync();
    }

    [When(@"^the user opens LDAP account ""(\w+)""$")]
    public async Task OpenLdapAccount(string userName)
    {
        await AccountAsync(userName);
        await driver.UpdateUserAsync(userName, user => user.LoginMethod = LoginMethod.Ldap);
        await OpenAccountAsync(userName);
    }

    [When(@"^the user clicks ""Send set-password email"" for ""(\w+)""$")]
    public async Task SendSetPasswordEmail(string userName)
    {
        var page = await OpenAccountAsync(userName);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_SendSetPasswordEmail") }).ClickAsync();
    }

    [When(@"^the user deactivates ""(\w+)"" and confirms$")]
    public async Task Deactivate(string userName)
    {
        var page = await OpenAccountAsync(userName);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Deactivate"), Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Deactivate"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("User_Deactivated", userName))).ToBeVisibleAsync();
    }

    [When(@"^the user deletes ""(\w+)"", keeps the default and confirms$")]
    public async Task Delete(string userName)
    {
        var dialog = await OpenDeleteDialogAsync(userName);
        await Expect(dialog.GetByRole(AriaRole.Radio, new() { Name = driver.Text("User_Delete_KeepData") })).ToBeCheckedAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Delete"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    /// <summary>The dialog to delete "ben".</summary>
    [When(@"^the user cancels the dialog$")]
    public async Task CancelDelete()
    {
        var dialog = await OpenDeleteDialogAsync(Ben);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Cancel"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Then(@"^only ""(\w+)"" is listed$")]
    public async Task OnlyListed(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(ListSteps.DataRows(page)).ToHaveCountAsync(1);
        await Expect(ListSteps.Row(page, userName)).ToBeVisibleAsync();
    }

    [Then(@"^the account is created and the message states that the invitation was sent$")]
    public async Task CreatedAndInvited()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("User_Form_Created", NewUser))).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Text("User_EmailSent", Email(NewUser)))).ToBeVisibleAsync();
        await Expect(ListSteps.Row(page, NewUser)).ToBeVisibleAsync();
        Assert.Contains(driver.Server.Emails.Sent, mail => mail.To.Address == Email(NewUser));
    }

    [Then(@"^a warning states that the account was created but the email was not sent$")]
    public async Task CreatedNotSent()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("User_Form_Created", NewUser))).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Text("User_EmailFailed", Email(NewUser)))).ToBeVisibleAsync();
    }

    [Then(@"^the profile fields are disabled and the hint states that the profile comes from LDAP$")]
    public async Task ProfileReadOnly()
    {
        var page = await driver.PageAsync();
        foreach (var field in new[] { "User_Field_UserName", "User_Field_Email", "User_Field_FirstName", "User_Field_LastName" })
        {
            await Expect(page.GetByLabel(driver.Text(field))).ToBeDisabledAsync();
        }

        await Expect(page.GetByText(driver.Text("User_Form_ExternalHint", driver.Text("User_LoginMethod_Ldap")))).ToBeVisibleAsync();
    }

    [Then(@"^a success message names ""([^""]+)""$")]
    public async Task SuccessNames(string address)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("User_EmailSent", address))).ToBeVisibleAsync();
        Assert.Contains(driver.Server.Emails.Sent, mail => mail.To.Address == address);
    }

    [Then(@"^""(\w+)"" is shown as deactivated in the list$")]
    public async Task ShownDeactivated(string userName)
    {
        var page = await driver.GotoAsync("/users");
        await Expect(ListSteps.Row(page, userName)).ToContainTextAsync(driver.Text("User_Status_Deactivated"));
    }

    [Then(@"^""(\w+)"" disappears from the list and a success message is shown$")]
    public async Task Disappears(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("User_Deleted", userName))).ToBeVisibleAsync();
        page = await driver.GotoAsync("/users");
        await Expect(ListSteps.DataRows(page).First).ToBeVisibleAsync();
        await Expect(ListSteps.Row(page, userName)).ToHaveCountAsync(0);
    }

    private static string Email(string userName) => userName == Ben ? "ben@example.com" : $"{userName}@example.org";

    /// <summary>Creates the account without permissions; keeps the user who acts.</summary>
    private async Task AccountAsync(string userName)
    {
        if (driver.HasUser(userName))
        {
            return;
        }

        var actor = driver.Actor;
        await driver.CreateUserAsync(userName, []);
        if (userName == Ben)
        {
            await driver.UpdateUserAsync(Ben, user => (user.Email, user.NormalizedEmail) = (Email(Ben), Email(Ben).ToUpperInvariant()));
        }

        driver.Actor = actor;
    }

    private async Task<IPage> OpenAsync(string path)
    {
        await driver.ActAsync();
        return await driver.GotoAsync(path);
    }

    private async Task<IPage> OpenAccountAsync(string userName)
    {
        await AccountAsync(userName);
        return await OpenAsync($"/users/{driver.User(userName).Id}");
    }

    private async Task<ILocator> OpenDeleteDialogAsync(string userName)
    {
        var page = await OpenAccountAsync(userName);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Delete"), Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToContainTextAsync(driver.Text("User_Delete_Confirm", userName));
        return dialog;
    }

    [Given(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d)$")]
    public async Task WalletBalance(string userName, string balance)
    {
        await AccountAsync(userName);
        await driver.CreditWalletAsync(userName, decimal.Parse(balance, System.Globalization.CultureInfo.InvariantCulture));
    }

    [When(@"^the user deletes ""(\w+)""$")]
    public async Task OpensDelete(string userName) => _dialog = await OpenDeleteDialogAsync(userName);

    [Then(@"^the dialog says that the wallet balance of (\d+\.\d\d) will be lost$")]
    public async Task WalletBalanceLost(string balance)
    {
        var amount = decimal.Parse(balance, System.Globalization.CultureInfo.InvariantCulture);
        await Expect(_dialog!.GetByTestId("wallet-balance-lost"))
            .ToHaveTextAsync(driver.Text("User_Delete_WalletBalance", Slotter.Configuration.CurrencyFormat.Format(amount, "EUR")));
    }

    private ILocator? _dialog;

    [Then(@"^the page offers no ""New user""$")]
    public async Task NoNewUser()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("users")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = driver.Text("User_List_New") })).ToHaveCountAsync(0);
    }
}
