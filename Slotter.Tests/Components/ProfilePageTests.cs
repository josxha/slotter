using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;
using Slotter.Users;

namespace Slotter.Tests.Components;

/// <summary>
/// Profile page and personal data download through HTTP with the real form mapping.
/// "student-number" is read-only for the user and comes before the editable "department".
/// </summary>
public sealed class ProfilePageTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly SlotterWebFactory _factory = new(new Dictionary<string, string>
    {
        ["Users:Attributes:0:Key"] = "student-number",
        ["Users:Attributes:0:Label"] = "Student number",
        ["Users:Attributes:1:Key"] = "department",
        ["Users:Attributes:1:Label"] = "Department",
        ["Users:Attributes:1:EditableByUser"] = "true",
        ["Users:Attributes:1:Required"] = "true",
    });
    private HttpClient _client = default!;
    private string _userId = "";

    public async Task InitializeAsync()
    {
        _client = _factory.Client();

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

        await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Saving_the_profile_stores_the_editable_value_after_a_read_only_one()
    {
        var response = await _client.PostFormAsync("/account/manage", "profile", new() { ["Input.Values[0].Value"] = "Physics" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(new Dictionary<string, string> { ["department"] = "Physics", ["student-number"] = "4711" }, await StoredAsync());
    }

    [Fact]
    public async Task Saving_the_profile_without_a_required_value_shows_an_error_and_keeps_the_values()
    {
        var response = await _client.PostFormAsync("/account/manage", "profile", new() { ["Input.Values[0].Value"] = "" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This field is required.", await response.Content.ReadAsStringAsync());
        Assert.Equal(new Dictionary<string, string> { ["student-number"] = "4711" }, await StoredAsync());
    }

    [Fact]
    public async Task Registration_without_a_required_value_shows_an_error_and_creates_no_account()
    {
        using var client = _factory.Client();
        var response = await client.PostFormAsync("/account/register", "register", new()
        {
            ["Input.Email"] = "anna@example.org",
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
            ["Input.Values[0].Value"] = "",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This field is required.", await response.Content.ReadAsStringAsync());
        using var scope = _factory.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync("anna@example.org"));
    }

    [Fact]
    public async Task Personal_data_download_contains_attribute_values_and_the_preferred_language()
    {
        var response = await _client.PostFormAsync("/account/manage/download-personal-data", null, [], formPage: "/account/manage/personal-data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = JsonSerializer.Deserialize<Dictionary<string, string?>>(await response.Content.ReadAsStringAsync())!;
        Assert.Equal("4711", data["attr:student-number"]);
        Assert.Equal("en", data["PreferredCulture"]); // set at sign-in
    }

    private async Task<Dictionary<string, string>> StoredAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.UserAttributeValues.AsNoTracking().Where(v => v.UserId == _userId).ToDictionaryAsync(v => v.Key, v => v.Value);
    }
}
