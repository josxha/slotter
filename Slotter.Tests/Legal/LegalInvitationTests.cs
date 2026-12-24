using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Legal;

/// <summary>First password from an invitation with legal documents (user-management, "Legal documents when accepting an invitation").</summary>
public sealed class LegalInvitationTests : IAsyncLifetime
{
    private const string Password = "Secret-456";
    private readonly SlotterWebFactory _factory = new(LegalSettings.With(new Dictionary<string, string>()));
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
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

    /// <summary>Account "ben" (with a password or invited without one) and the path of its set-password link.</summary>
    private async Task<string> BenAsync(bool withPassword, bool invitation = true)
    {
        var token = await WithUsersAsync(async users =>
        {
            var ben = new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true };
            var created = withPassword ? await users.CreateAsync(ben, "Secret-123") : await users.CreateAsync(ben);
            Assert.True(created.Succeeded);
            return await users.GeneratePasswordResetTokenAsync(ben);
        });
        return "/account/reset-password?code=" + WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)) + (invitation ? "&invitation=true" : "");
    }

    /// <summary>Fills the set-password form of <paramref name="link"/> with a valid password and <paramref name="checkboxes"/>.</summary>
    private async Task<HttpResponseMessage> SetPasswordAsync(string link, Dictionary<string, string> checkboxes)
    {
        var html = await _client.GetStringAsync(link);
        var code = System.Text.RegularExpressions.Regex.Match(html, "name=\"Input.Code\" value=\"([^\"]+)\"").Groups[1].Value;
        return await _client.PostFormAsync(link, "reset-password", new Dictionary<string, string>(checkboxes)
        {
            ["Input.Email"] = "ben@example.org",
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
            ["Input.Code"] = WebUtility.HtmlDecode(code),
        });
    }

    private Task<ApplicationUser> FindBenAsync() => WithUsersAsync(async users => (await users.FindByNameAsync("ben"))!);

    [Fact]
    public async Task Invitation_link_shows_the_checkboxes()
    {
        var html = await _client.GetStringAsync(await BenAsync(withPassword: false));

        Assert.Contains("data-mud-static-name=\"Input.AcceptTerms\"", html);
        Assert.Contains("data-mud-static-name=\"Input.ConfirmPrivacyPolicy\"", html);
    }

    [Fact]
    public async Task Invitation_without_the_checkboxes_sets_no_password()
    {
        var response = await SetPasswordAsync(await BenAsync(withPassword: false), new() { ["Input.AcceptTerms"] = "true" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Confirm that you have read the privacy policy to continue.", await response.Content.ReadAsStringAsync());
        Assert.False(await WithUsersAsync(async users => await users.HasPasswordAsync((await users.FindByNameAsync("ben"))!)));
    }

    /// <summary>A link without the flag (e.g. sent before) still requires the checkboxes and shows them after the first submit.</summary>
    [Fact]
    public async Task Link_without_the_flag_still_requires_the_checkboxes()
    {
        var response = await SetPasswordAsync(await BenAsync(withPassword: false, invitation: false), []);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Accept the terms of use to continue.", html);
        Assert.Contains("data-mud-static-name=\"Input.AcceptTerms\"", html);
        Assert.Null((await FindBenAsync()).PasswordHash);
    }

    [Fact]
    public async Task Invitation_with_the_checkboxes_sets_the_password_and_stores_the_times()
    {
        var response = await SetPasswordAsync(await BenAsync(withPassword: false), LegalSettings.BothChecked);

        Assert.Equal("/account/reset-password-confirmation", LegalSettings.Location(response).AbsolutePath);
        var ben = await FindBenAsync();
        Assert.NotNull(ben.PasswordHash);
        Assert.NotNull(ben.TermsAcceptedAt);
        Assert.NotNull(ben.PrivacyPolicyConfirmedAt);
    }

    [Fact]
    public async Task Reset_of_an_existing_password_is_not_asked()
    {
        var link = await BenAsync(withPassword: true, invitation: false);

        Assert.DoesNotContain("accept-terms", await _client.GetStringAsync(link));
        var response = await SetPasswordAsync(link, []);

        Assert.Equal("/account/reset-password-confirmation", LegalSettings.Location(response).AbsolutePath);
        Assert.Null((await FindBenAsync()).TermsAcceptedAt);
    }

    /// <summary>Without a valid link the page says nothing about whether the account has a password.</summary>
    [Fact]
    public async Task Invalid_link_does_not_reveal_an_account_without_password()
    {
        await BenAsync(withPassword: false);
        var link = "/account/reset-password?code=" + WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("wrong"));

        var html = await (await SetPasswordAsync(link, [])).Content.ReadAsStringAsync();

        Assert.DoesNotContain("Accept the terms of use to continue.", html);
    }
}
