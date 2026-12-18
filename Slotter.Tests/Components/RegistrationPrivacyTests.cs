using System.Net;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>Registration and email change do not reveal whether an address has an account (local-accounts).</summary>
public sealed class RegistrationPrivacyTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;

    public async Task InitializeAsync()
    {
        _client = _factory.Client();
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true }, Password)).Succeeded);
        Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "anna", Email = "anna@example.org", EmailConfirmed = true }, Password)).Succeeded);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private Task<HttpResponseMessage> RegisterAsync(string email, string password) =>
        _client.PostFormAsync("/account/register", "register", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.ConfirmPassword"] = password,
        });

    [Theory]
    [InlineData("ben@example.org")]
    [InlineData("new@example.org")]
    public async Task Weak_password_gets_the_same_errors_for_used_and_new_addresses(string email)
    {
        var response = await RegisterAsync(email, "aaaaaa");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("digit", html);
        Assert.DoesNotContain("register-confirmation", response.RequestMessage?.RequestUri?.ToString() ?? "");
    }

    [Theory]
    [InlineData("BEN@example.org")]
    [InlineData("new@example.org")]
    public async Task Used_and_new_addresses_get_the_same_confirmation_redirect(string email)
    {
        var response = await RegisterAsync(email, Password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/register-confirmation", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Address_used_as_user_name_gets_the_confirmation_redirect_and_no_account()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "carl@example.org", Email = "carl@other.example.org", EmailConfirmed = true }, Password)).Succeeded);
        }

        var response = await RegisterAsync("carl@example.org", Password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/register-confirmation", response.Headers.Location?.ToString());
        using var check = _factory.Services.CreateScope();
        Assert.Null(await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync("carl@example.org"));
    }

    [Fact]
    public async Task Confirmation_page_answers_the_same_for_unknown_addresses()
    {
        var known = await _client.GetAsync("/account/register-confirmation?email=ben%40example.org");
        var unknown = await _client.GetAsync("/account/register-confirmation?email=nobody%40example.org");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (known.StatusCode, unknown.StatusCode));
    }

    [Fact]
    public async Task Email_page_sends_the_link_also_for_a_used_address()
    {
        var login = await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "anna", ["Input.Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        var used = await _client.PostFormAsync("/account/manage/email", "change-email", new() { ["Input.NewEmail"] = "ben@example.org" });
        var free = await _client.PostFormAsync("/account/manage/email", "change-email", new() { ["Input.NewEmail"] = "anna2@example.org" });

        Assert.Equal(HttpStatusCode.OK, used.StatusCode);
        var usedHtml = await used.Content.ReadAsStringAsync();
        var freeHtml = await free.Content.ReadAsStringAsync();
        Assert.Contains("Confirmation link", freeHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Confirmation link", usedHtml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Opening_the_link_for_a_used_address_keeps_the_email()
    {
        string query;
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var anna = (await users.FindByNameAsync("anna"))!;
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateChangeEmailTokenAsync(anna, "ben@example.org")));
            query = $"userId={anna.Id}&email=ben%40example.org&code={code}";
        }

        var html = await _client.GetStringAsync($"/account/confirm-email-change?{query}");

        Assert.Contains("used by another account", html);
        using var check = _factory.Services.CreateScope();
        Assert.Equal("anna@example.org", (await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("anna"))!.Email);
    }
}
