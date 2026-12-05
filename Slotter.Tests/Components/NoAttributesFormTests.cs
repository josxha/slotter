using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Tests.Components;

/// <summary>Registration and profile forms of an instance without <c>Users:Attributes</c>: the post has no attribute fields.</summary>
public sealed partial class NoAttributesFormTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"slotter-web-{Guid.NewGuid():N}");
    private WebApplicationFactory<Program> _factory = default!;
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:DefaultConnection", $"DataSource={Path.Combine(_directory, "app.db")};Pooling=false")
            .UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(_directory, "logs", "slotter-.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort; SQLite may still hold the file briefly.
        }
    }

    [Fact]
    public async Task Registration_without_attributes_creates_the_account()
    {
        var response = await PostFormAsync("/account/register", "register", new()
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
    public async Task Saving_the_profile_without_attributes_succeeds()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true }, Password)).Succeeded);
        }

        await PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
        var response = await PostFormAsync("/account/manage", "profile", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>Loads the form page for the antiforgery token, then posts the fields.</summary>
    private async Task<HttpResponseMessage> PostFormAsync(string action, string formName, Dictionary<string, string> fields)
    {
        var page = await _client.GetStringAsync(action);
        var token = AntiforgeryToken().Match(page);
        Assert.True(token.Success, $"No antiforgery token on {action}");
        var form = new Dictionary<string, string>(fields)
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
            ["_handler"] = formName,
        };
        return await _client.PostAsync(action, new FormUrlEncodedContent(form));
    }

    [GeneratedRegex("<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
