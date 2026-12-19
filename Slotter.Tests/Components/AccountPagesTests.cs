using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>
/// Static account pages through HTTP with the real form mapping: email change and confirmation, resending the
/// confirmation email, the registration confirmation page and setting a first password.
/// </summary>
public sealed class AccountPagesTests : IAsyncLifetime
{
    private const string Password = SlotterWebFactory.UserPassword;
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;

    public async Task InitializeAsync()
    {
        await WithUsersAsync(async users =>
        {
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true }, Password)).Succeeded);
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "carl", Email = "carl@example.org" }, Password)).Succeeded);
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "dora", Email = "dora@example.org", EmailConfirmed = true })).Succeeded);
            return true;
        });

        _client = _factory.Client();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<T> WithUsersAsync<T>(Func<UserManager<ApplicationUser>, Task<T>> action)
    {
        using var scope = _factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
    }

    private Task<ApplicationUser> FindAsync(string userName) => WithUsersAsync(async users => (await users.FindByNameAsync(userName))!);

    private Task SignInAsync(string userName) => SlotterWebFactory.SignInAsync(_client, userName);

    private Task<string> ChangeLinkQueryAsync(string userName, string email) => WithUsersAsync(async users =>
    {
        var user = (await users.FindByNameAsync(userName))!;
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateChangeEmailTokenAsync(user, email)));
        return $"userId={user.Id}&email={Uri.EscapeDataString(email)}&code={code}";
    });

    [Fact]
    public async Task Opening_the_change_link_sets_the_new_email()
    {
        var query = await ChangeLinkQueryAsync("ben", "ben.new@example.org");

        var html = await _client.GetStringAsync($"/account/confirm-email-change?{query}");

        Assert.Contains("Thank you for confirming your email change.", html);
        var ben = await WithUsersAsync(users => users.FindByEmailAsync("ben.new@example.org"));
        Assert.NotNull(ben);
    }

    [Fact]
    public async Task Confirmed_email_change_keeps_the_user_name()
    {
        var query = await ChangeLinkQueryAsync("ben", "ben.new@example.org");

        await _client.GetStringAsync($"/account/confirm-email-change?{query}");

        Assert.Equal("ben", (await WithUsersAsync(users => users.FindByEmailAsync("ben.new@example.org")))!.UserName);
    }

    [Fact]
    public async Task Confirmed_email_change_moves_a_user_name_equal_to_the_old_email()
    {
        await WithUsersAsync(async users => (await users.CreateAsync(
            new ApplicationUser { UserName = "anna@example.org", Email = "Anna@example.org", EmailConfirmed = true }, Password)).Succeeded);
        var query = await ChangeLinkQueryAsync("anna@example.org", "anna.new@example.org");

        await _client.GetStringAsync($"/account/confirm-email-change?{query}");

        var anna = await WithUsersAsync(users => users.FindByEmailAsync("anna.new@example.org"));
        Assert.Equal("anna.new@example.org", anna!.UserName);
        Assert.Null(await WithUsersAsync(users => users.FindByNameAsync("anna@example.org")));
    }

    [Fact]
    public async Task Change_link_to_another_accounts_user_name_is_rejected()
    {
        await WithUsersAsync(async users => (await users.CreateAsync(new ApplicationUser { UserName = "eve@example.org" }, Password)).Succeeded);
        var query = await ChangeLinkQueryAsync("ben", "eve@example.org");

        var html = await _client.GetStringAsync($"/account/confirm-email-change?{query}");

        Assert.Contains("This email address is used by another account.", System.Net.WebUtility.HtmlDecode(html));
        var ben = await FindAsync("ben");
        Assert.Equal(("ben", "ben@example.org"), (ben.UserName, ben.Email));
    }

    [Fact]
    public async Task Change_link_with_a_wrong_code_does_not_tell_whether_a_user_name_is_taken()
    {
        await WithUsersAsync(async users => (await users.CreateAsync(new ApplicationUser { UserName = "eve@example.org" }, Password)).Succeeded);
        var ben = await FindAsync("ben");

        var html = await _client.GetStringAsync($"/account/confirm-email-change?userId={ben.Id}&email=eve%40example.org&code=AAAA");

        Assert.Contains("Error changing email.", html);
        Assert.DoesNotContain("used by another account", System.Net.WebUtility.HtmlDecode(html));
    }

    [Fact]
    public async Task Change_link_to_another_accounts_email_is_rejected()
    {
        var query = await ChangeLinkQueryAsync("ben", "carl@example.org");

        var html = await _client.GetStringAsync($"/account/confirm-email-change?{query}");

        Assert.Contains("This email address is used by another account.", System.Net.WebUtility.HtmlDecode(html));
        Assert.Equal("ben@example.org", (await FindAsync("ben")).Email);
    }

    [Fact]
    public async Task Change_link_without_parameters_goes_to_sign_in()
    {
        var response = await _client.GetAsync("/account/confirm-email-change");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("account/login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Change_link_for_an_unknown_account_or_with_a_wrong_code_changes_nothing()
    {
        var unknown = await _client.GetStringAsync("/account/confirm-email-change?userId=missing&email=x%40example.org&code=AAAA");
        Assert.Contains("Unable to load user with ID", unknown);

        var ben = await FindAsync("ben");
        var wrong = await _client.GetStringAsync($"/account/confirm-email-change?userId={ben.Id}&email=x%40example.org&code=AAAA");
        Assert.Contains("Error changing email.", wrong);
        Assert.Equal("ben@example.org", (await FindAsync("ben")).Email);
    }

    [Fact]
    public async Task Email_page_keeps_an_unchanged_address()
    {
        await SignInAsync("ben");
        Assert.Contains("ben@example.org", await _client.GetStringAsync("/account/manage/email"));

        var response = await _client.PostFormAsync("/account/manage/email", "change-email", new() { ["Input.NewEmail"] = "ben@example.org" });

        Assert.Contains("Your email is unchanged.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Email_page_resends_the_verification_for_an_unconfirmed_address()
    {
        await SignInAsync("ben");
        await WithUsersAsync(async users => (await users.SetEmailAsync((await users.FindByNameAsync("ben"))!, "ben2@example.org")).Succeeded);

        var response = await _client.PostFormAsync("/account/manage/email", "send-verification", [], "/account/manage/email");

        Assert.Contains("Verification email sent.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("carl@example.org")]
    [InlineData("nobody@example.org")]
    public async Task Resending_the_confirmation_answers_the_same_for_known_and_unknown_addresses(string email)
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/resend-email-confirmation")).StatusCode);

        var response = await _client.PostFormAsync("/account/resend-email-confirmation", "resend-email-confirmation", new() { ["Input.Email"] = email });

        Assert.Contains("Verification email sent.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registration_confirmation_without_address_goes_home()
    {
        var response = await _client.GetAsync("/account/register-confirmation");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task Account_without_password_sets_one()
    {
        await WithUsersAsync(async users => (await users.AddPasswordAsync((await users.FindByNameAsync("dora"))!, Password)).Succeeded);
        await SignInAsync("dora");
        await WithUsersAsync(async users => (await users.RemovePasswordAsync((await users.FindByNameAsync("dora"))!)).Succeeded);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage/set-password")).StatusCode);

        var weak = await _client.PostFormAsync("/account/manage/set-password", "set-password",
            new() { ["Input.NewPassword"] = "aaaaaa", ["Input.ConfirmPassword"] = "aaaaaa" });
        Assert.Equal(HttpStatusCode.OK, weak.StatusCode);
        Assert.False(await WithUsersAsync(async users => await users.HasPasswordAsync((await users.FindByNameAsync("dora"))!)));

        var response = await _client.PostFormAsync("/account/manage/set-password", "set-password",
            new() { ["Input.NewPassword"] = "Other-456", ["Input.ConfirmPassword"] = "Other-456" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await WithUsersAsync(async users => await users.CheckPasswordAsync((await users.FindByNameAsync("dora"))!, "Other-456")));
    }

    [Fact]
    public async Task Password_is_changed_with_the_current_one()
    {
        await SignInAsync("ben");
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage/change-password")).StatusCode);

        var wrong = await _client.PostFormAsync("/account/manage/change-password", "change-password", new()
        {
            ["Input.OldPassword"] = "Wrong-123", ["Input.NewPassword"] = "Other-456", ["Input.ConfirmPassword"] = "Other-456",
        });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Contains("Incorrect password", await wrong.Content.ReadAsStringAsync());

        var response = await _client.PostFormAsync("/account/manage/change-password", "change-password", new()
        {
            ["Input.OldPassword"] = Password, ["Input.NewPassword"] = "Other-456", ["Input.ConfirmPassword"] = "Other-456",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await WithUsersAsync(async users => await users.CheckPasswordAsync((await users.FindByNameAsync("ben"))!, "Other-456")));
    }

    [Fact]
    public async Task Change_password_page_sends_an_account_without_password_to_set_one()
    {
        await WithUsersAsync(async users => (await users.AddPasswordAsync((await users.FindByNameAsync("dora"))!, Password)).Succeeded);
        await SignInAsync("dora");
        await WithUsersAsync(async users => (await users.RemovePasswordAsync((await users.FindByNameAsync("dora"))!)).Succeeded);

        var response = await _client.GetAsync("/account/manage/change-password");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("account/manage/set-password", response.Headers.Location?.ToString());
    }
}
