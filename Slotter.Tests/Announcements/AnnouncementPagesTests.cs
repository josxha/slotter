using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Announcements;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Announcements;

/// <summary>Management page access and the announcements on the home page.</summary>
public sealed class AnnouncementPagesTests : IAsyncLifetime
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

    private async Task AddAsync(string title, AnnouncementAudience audience, string text = "Line 1\nLine 2")
    {
        using var scope = _factory.Services.CreateScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var now = scope.ServiceProvider.GetRequiredService<LocalClock>().Now;
        db.Announcements.Add(new Announcement { Title = title, Text = text, Audience = audience, CreatedAt = now.AddDays(-1) });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Management_page_needs_manage_announcements()
    {
        using var editor = await SignedInAsync("editor", Permissions.ManageAnnouncements);
        using var member = await SignedInAsync("jdoe", Permissions.BookResources);

        Assert.Contains("href=\"announcements/new\"", await editor.GetStringAsync("/announcements"));
        var denied = await member.GetAsync("/announcements");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("access-denied", denied.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"announcements\"", await editor.GetStringAsync("/"));
        Assert.DoesNotContain("href=\"announcements\"", await member.GetStringAsync("/"));
    }

    [Fact]
    public async Task Visitors_see_announcements_for_everyone()
    {
        await AddAsync("Closed on Friday", AnnouncementAudience.Everyone);
        await AddAsync("New resin", AnnouncementAudience.SignedIn);
        using var visitor = _factory.Client();
        using var member = await SignedInAsync("jdoe", Permissions.BookResources);

        var visitorPage = await visitor.GetStringAsync("/");
        Assert.Contains("Closed on Friday", visitorPage);
        Assert.DoesNotContain("New resin", visitorPage);
        Assert.Contains("New resin", await member.GetStringAsync("/"));
    }

    [Fact]
    public async Task Title_and_text_are_encoded()
    {
        await AddAsync("<script>alert(1)</script>", AnnouncementAudience.Everyone, "<b>x</b>");
        using var visitor = _factory.Client();

        var page = await visitor.GetStringAsync("/");

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", page);
        Assert.DoesNotContain("<script>alert", page);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", page);
    }
}
