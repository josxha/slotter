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

/// <summary>
/// Profile page and personal data download through HTTP with the real form mapping.
/// "student-number" is read-only for the user and comes before the editable "department".
/// </summary>
public sealed partial class ProfilePageTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"slotter-web-{Guid.NewGuid():N}");
    private WebApplicationFactory<Program> _factory = default!;
    private HttpClient _client = default!;
    private string _userId = "";

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:DefaultConnection", $"DataSource={Path.Combine(_directory, "app.db")};Pooling=false")
            .UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(_directory, "logs", "slotter-.json"))
            .UseSetting("Users:Attributes:0:Key", "student-number")
            .UseSetting("Users:Attributes:0:Label", "Student number")
            .UseSetting("Users:Attributes:1:Key", "department")
            .UseSetting("Users:Attributes:1:Label", "Department")
            .UseSetting("Users:Attributes:1:EditableByUser", "true")
            .UseSetting("Users:Attributes:1:Required", "true"));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            _userId = user.Id;
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.UserAttributeValues.Add(new UserAttributeValue { UserId = user.Id, Key = "student-number", Value = "4711" });
            await db.SaveChangesAsync();
        }

        await PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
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
    public async Task Saving_the_profile_stores_the_editable_value_after_a_read_only_one()
    {
        var response = await PostFormAsync("/account/manage", "profile", new() { ["Input.Values[0].Value"] = "Physics" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(new Dictionary<string, string> { ["department"] = "Physics", ["student-number"] = "4711" }, await StoredAsync());
    }

    [Fact]
    public async Task Saving_the_profile_without_a_required_value_shows_an_error_and_keeps_the_values()
    {
        var response = await PostFormAsync("/account/manage", "profile", new() { ["Input.Values[0].Value"] = "" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This field is required.", await response.Content.ReadAsStringAsync());
        Assert.Equal(new Dictionary<string, string> { ["student-number"] = "4711" }, await StoredAsync());
    }

    [Fact]
    public async Task Personal_data_download_contains_attribute_values()
    {
        var response = await PostFormAsync("/account/manage/download-personal-data", null, [], formPage: "/account/manage/personal-data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = JsonSerializer.Deserialize<Dictionary<string, string?>>(await response.Content.ReadAsStringAsync())!;
        Assert.Equal("4711", data["attr:student-number"]);
    }

    private async Task<Dictionary<string, string>> StoredAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.UserAttributeValues.AsNoTracking().Where(v => v.UserId == _userId).ToDictionaryAsync(v => v.Key, v => v.Value);
    }

    /// <summary>Loads the form page for the antiforgery token, then posts the fields.</summary>
    private async Task<HttpResponseMessage> PostFormAsync(string action, string? formName, Dictionary<string, string> fields, string? formPage = null)
    {
        var page = await _client.GetStringAsync(formPage ?? action);
        var token = AntiforgeryToken().Match(page);
        Assert.True(token.Success, $"No antiforgery token on {formPage ?? action}");
        var form = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value) };
        if (formName is not null)
        {
            form["_handler"] = formName;
        }

        return await _client.PostAsync(action, new FormUrlEncodedContent(form));
    }

    [GeneratedRegex("<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
