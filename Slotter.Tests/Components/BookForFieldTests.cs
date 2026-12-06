using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>The required "Book for" field on the booking page follows "Book for others".</summary>
public sealed class BookForFieldTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync(string userName, params string[] permissions)
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            var role = new IdentityRole(userName + "-role");
            Assert.True((await roles.CreateAsync(role)).Succeeded);
            foreach (var permission in permissions)
            {
                Assert.True((await roles.AddClaimAsync(role, new Claim(Permissions.ClaimType, permission))).Succeeded);
            }

            Assert.True((await users.AddToRoleAsync(user, role.Name!)).Succeeded);
        }

        var client = _factory.Client();
        var login = await client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = userName, ["Input.Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    [Fact]
    public async Task Shown_only_with_book_for_others()
    {
        using var staff = await SignedInAsync("assistant", Permissions.BookResources, Permissions.BookForOthers);
        using var member = await SignedInAsync("jdoe", Permissions.BookResources);

        var staffPage = await staff.GetStringAsync("/book");
        var memberPage = await member.GetStringAsync("/book");

        Assert.Contains("data-testid=\"book-for\"", staffPage);
        Assert.Contains("data-testid=\"book-for-me\"", staffPage);
        Assert.DoesNotContain("data-testid=\"book-for\"", memberPage);
    }

    [Fact]
    public async Task Staff_choose_the_user_before_the_resources()
    {
        using var staff = await SignedInAsync("assistant", Permissions.BookResources, Permissions.BookForOthers);
        using var member = await SignedInAsync("jdoe", Permissions.BookResources);

        Assert.DoesNotContain("data-testid=\"booking-resources\"", await staff.GetStringAsync("/book"));
        Assert.Contains("data-testid=\"booking-resources\"", await member.GetStringAsync("/book"));
        Assert.DoesNotContain("data-testid=\"book-for-continue\"", await staff.GetStringAsync("/book"));
        Assert.Contains("data-testid=\"book-for-continue\"", await staff.GetStringAsync("/book?resource=1"));
    }
}
