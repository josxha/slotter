using System.Net;
using Slotter.Authorization;
using Slotter.Components.Account;
using Slotter.Tests.Web;

namespace Slotter.Tests.Authentication;

/// <summary>Redirect after sign-in to the return URL, without open redirects.</summary>
public sealed class LoginReturnUrlTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Theory]
    [InlineData(null, "https://example.org/", "")]
    [InlineData("calendar", "https://example.org/", "calendar")]
    [InlineData("/calendar?view=week", "https://example.org/", "calendar?view=week")]
    // Dot segments are resolved like the browser does.
    [InlineData("./roles", "https://example.org/", "roles")]
    [InlineData("/x/../roles", "https://example.org/", "roles")]
    [InlineData("/x/%2e%2e/roles", "https://example.org/", "roles")]
    [InlineData("../roles", "https://example.org/slotter/", "")]
    [InlineData("/slotter/roles", "http://example.org/slotter/", "roles")]
    [InlineData("/roles", "http://example.org/slotter/", "")]
    [InlineData("https://example.org/calendar", "https://example.org/", "calendar")]
    [InlineData("https://example.org/calendar", "http://example.org/", "calendar")]
    [InlineData("http://EXAMPLE.org/calendar?view=week#now", "https://example.org/", "calendar?view=week#now")]
    [InlineData("https://example.org/slotter/calendar", "http://example.org/slotter/", "calendar")]
    [InlineData("https://example.org/slotter", "http://example.org/slotter/", "")]
    [InlineData("https://example.org:8443/calendar", "https://example.org/", "")]
    [InlineData("https://other.example.org/calendar", "https://example.org/", "")]
    [InlineData("https://example.org/other/calendar", "https://example.org/slotter/", "")]
    [InlineData("javascript:alert(1)", "https://example.org/", "")]
    [InlineData("//other.example.org/calendar", "https://example.org/", "")]
    [InlineData("https://example.org///other.example.org/calendar", "https://example.org/", "")]
    [InlineData("https://example.org/\\\\other.example.org/calendar", "https://example.org/", "")]
    [InlineData("https://example.org/slotter///other.example.org", "http://example.org/slotter/", "")]
    [InlineData("https://example.org/slotter/calendar//week", "http://example.org/slotter/", "calendar//week")]
    // Not well-formed as relative URI (backslash); rejected by the absolute branch.
    [InlineData("/\\other.example.org/calendar", "https://example.org/", "")]
    public void Local_target_stays_in_the_app(string? uri, string baseUri, string expected) =>
        Assert.Equal(expected, IdentityRedirectManager.LocalTarget(uri, baseUri));

    [Theory]
    [InlineData("http://localhost/calendar", "/calendar")]
    [InlineData("https://localhost/calendar", "/calendar")]
    [InlineData("calendar", "/calendar")]
    [InlineData("https://other.example.org/calendar", "/")]
    [InlineData("https://localhost///other.example.org/calendar", "/")]
    // "anna" holds no permission: pages she may not open lead home; pages without policy and unknown paths are kept.
    [InlineData("/roles", "/")]
    [InlineData("/roles/1?tab=members", "/")]
    [InlineData("/account/manage", "/account/manage")]
    [InlineData("/no-such-page", "/no-such-page")]
    [InlineData("./roles", "/")]
    [InlineData("/x/../roles", "/")]
    [InlineData("/%72oles", "/")]
    public async Task Sign_in_redirects_to_the_return_url_inside_the_app(string returnUrl, string expectedPath)
    {
        // The first account becomes administrator.
        await _factory.CreateUserAsync("admin");
        await _factory.SignedInClientAsync("anna");
        var client = _factory.Client();

        var response = await client.PostFormAsync($"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}", "login",
            new() { ["Input.UserName"] = "anna", ["Input.Password"] = "Secret-123" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expectedPath, new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
    }

    [Fact]
    public async Task Sign_in_keeps_a_return_url_to_a_page_the_user_may_open()
    {
        await _factory.CreateUserAsync("admin");
        await _factory.CreateUserAsync("ben", Permissions.ManageRoles);
        var client = _factory.Client();

        var response = await client.PostFormAsync("/account/login?returnUrl=%2Froles", "login",
            new() { ["Input.UserName"] = "ben", ["Input.Password"] = "Secret-123" });

        Assert.Equal("/roles", new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
    }
}
