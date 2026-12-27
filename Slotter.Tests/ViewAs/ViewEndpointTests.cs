using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Web;
using Slotter.ViewAs;

namespace Slotter.Tests.ViewAs;

/// <summary>Start and end endpoints, the cookie check of views, blocked account pages and account activity through HTTP.</summary>
public sealed class ViewEndpointTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;
    private ApplicationUser _jdoe = default!;

    public async Task InitializeAsync()
    {
        // The first account is an administrator.
        _client = await _factory.SignedInClientAsync("admin");
        _jdoe = await _factory.CreateUserAsync("jdoe", Permissions.BookResources);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private Task<HttpResponseMessage> StartAsync(Dictionary<string, string> fields) =>
        _client.PostFormAsync("/account/view-as/start", null, fields, formPage: "/");

    private Task<HttpResponseMessage> StartAsUserAsync(string userId) =>
        StartAsync(new() { ["kind"] = ViewEndpoints.KindUser, ["userId"] = userId });

    private async Task<List<EventLogEntry>> EventsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EventLogEntries.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
    }

    [Fact]
    public async Task View_as_user_shows_the_banner_blocks_account_pages_and_ends()
    {
        var start = await StartAsUserAsync(_jdoe.Id);

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/", start.Headers.Location!.OriginalString);
        var home = await _client.GetStringAsync("/bookings");
        Assert.Contains("data-testid=\"view-banner\"", home);
        Assert.Contains("Viewing as jdoe", home);
        var profile = await _client.GetAsync("/account/manage");
        Assert.Equal(HttpStatusCode.Redirect, profile.StatusCode);
        Assert.EndsWith("/view-as/not-available", profile.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await _client.GetAsync("/account/manage/calendar")).StatusCode);

        var end = await _client.PostFormAsync("/account/view-as/end", null, new() { ["returnUrl"] = "bookings" }, formPage: "/");

        Assert.Equal(HttpStatusCode.Redirect, end.StatusCode);
        Assert.Equal("/bookings", end.Headers.Location!.OriginalString);
        Assert.DoesNotContain("data-testid=\"view-banner\"", await _client.GetStringAsync("/bookings"));
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage")).StatusCode);
        var types = (await EventsAsync()).Select(e => e.Type).ToList();
        Assert.Contains(EventTypes.Authentication.ViewAsUserStarted, types);
        Assert.Contains(EventTypes.Authentication.ViewEnded, types);
    }

    [Fact]
    public async Task View_as_roles_applies_the_roles_permissions_to_pages()
    {
        string roleId;
        using (var scope = _factory.Services.CreateScope())
        {
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            roleId = (await roleManager.FindByNameAsync("jdoe-role"))!.Id;
        }

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/roles")).StatusCode);

        var start = await StartAsync(new() { ["kind"] = ViewEndpoints.KindRoles, ["roleIds"] = roleId });

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var roles = await _client.GetAsync("/roles");
        Assert.Equal(HttpStatusCode.Redirect, roles.StatusCode);
        Assert.Contains("access-denied", roles.Headers.Location!.OriginalString);
        Assert.Contains("Viewing as jdoe-role", await _client.GetStringAsync("/book"));
    }

    [Fact]
    public async Task A_rejected_start_returns_to_the_page_with_the_issue()
    {
        var start = await StartAsUserAsync("missing");

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal($"/view-as?error={ViewIssues.UserNotFound}", start.Headers.Location!.OriginalString);
        Assert.Contains("The user no longer exists.", await _client.GetStringAsync(start.Headers.Location));
    }

    [Fact]
    public async Task A_view_that_is_no_longer_allowed_ends_on_the_next_request()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await StartAsUserAsync(_jdoe.Id)).StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var jdoe = (await users.FindByIdAsync(_jdoe.Id))!;
            jdoe.IsDeactivated = true;
            Assert.True((await users.UpdateAsync(jdoe)).Succeeded);
        }

        var first = await _client.GetStringAsync("/bookings");
        var second = await _client.GetStringAsync("/bookings");

        Assert.DoesNotContain("data-testid=\"view-banner\"", first);
        Assert.Contains("Your view has ended because it is no longer allowed.", first);
        Assert.DoesNotContain("data-testid=\"view-ended\"", second);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/roles")).StatusCode);
        var ended = (await EventsAsync()).Last(e => e.Type == EventTypes.Authentication.ViewEnded);
        Assert.Equal(ViewEndReasons.NoLongerAllowed, ended.Details[EventDetailKeys.Reason]);
    }

    [Fact]
    public async Task Signing_out_ends_the_view_and_activity_stays_the_viewers()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Users.Where(u => u.Id == _jdoe.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActivityAt, new DateTime(2020, 1, 1)));
        }

        Assert.Equal(HttpStatusCode.Redirect, (await StartAsUserAsync(_jdoe.Id)).StatusCode);
        await _client.GetStringAsync("/bookings");
        var logout = await _client.PostFormAsync("/account/logout", null, new() { ["returnUrl"] = "" }, formPage: "/");

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        var ended = (await EventsAsync()).Last(e => e.Type == EventTypes.Authentication.ViewEnded);
        Assert.Equal(ViewEndReasons.SignedOut, ended.Details[EventDetailKeys.Reason]);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(new DateTime(2020, 1, 1), await db.Users.Where(u => u.Id == _jdoe.Id).Select(u => u.LastActivityAt).SingleAsync());
        }

        Assert.Equal(HttpStatusCode.Redirect, (await _client.GetAsync("/bookings")).StatusCode);
    }

    [Fact]
    public async Task Menu_page_and_user_form_offer_views_only_to_permitted_users()
    {
        var home = await _client.GetStringAsync("/bookings");
        Assert.Contains("href=\"view-as\"", home);
        var page = await _client.GetStringAsync("/view-as");
        Assert.Contains("data-testid=\"view-as-roles\"", page);
        Assert.Contains("data-testid=\"view-as-user\"", page);
        Assert.Contains("jdoe-role", page);
        Assert.Contains("View as this user", await _client.GetStringAsync($"/users/{_jdoe.Id}"));
        Assert.DoesNotContain("View as this user", await _client.GetStringAsync($"/users/{(await AdminIdAsync())}"));

        using var jdoe = _factory.Client();
        await SlotterWebFactory.SignInAsync(jdoe, "jdoe");
        Assert.DoesNotContain("href=\"view-as\"", await jdoe.GetStringAsync("/bookings"));
        Assert.Equal(HttpStatusCode.Redirect, (await jdoe.GetAsync("/view-as")).StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await StartAsUserAsync(_jdoe.Id)).StatusCode);
        var inView = await _client.GetStringAsync("/bookings");
        Assert.DoesNotContain("href=\"view-as\"", inView);
        Assert.Contains("data-testid=\"user-menu-view\"", inView);
        Assert.Contains("This page is not available while viewing as someone else.", await _client.GetStringAsync("/view-as/not-available"));
    }

    private async Task<string> AdminIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("admin"))!.Id;
    }
}
