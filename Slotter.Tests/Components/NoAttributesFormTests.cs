using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>
/// Registration and profile forms of an instance without <c>Users:Attributes</c>. The registration post carries other
/// <c>Input.*</c> fields but no attribute fields, so form mapping leaves the attribute list null.
/// </summary>
public sealed class NoAttributesFormTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly SlotterWebFactory _factory = new();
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

    [Fact]
    public async Task Registration_without_attributes_creates_the_account()
    {
        var response = await _client.PostFormAsync("/account/register", "register", new()
        {
            ["Input.Email"] = "anna@example.org",
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync("anna@example.org"));
    }

    [Fact]
    public async Task Saving_the_profile_without_attributes_returns_to_the_profile()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true }, Password)).Succeeded);
        }

        var login = await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.DoesNotContain("/account/login", login.Headers.Location?.ToString() ?? "/account/login");

        var response = await _client.PostFormAsync("/account/manage", "profile", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("/account/manage", response.Headers.Location?.ToString());
    }
}
