using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;

namespace Slotter.Tests.Authorization;

/// <summary>Whether a user may open a page, by the page's <c>[Authorize]</c> attributes. Policies here check a claim instead of the database.</summary>
public sealed class PageAccessTests : IDisposable
{
    private readonly ServiceProvider _services;

    public PageAccessTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var builder = services.AddAuthorizationBuilder();
        foreach (var permission in Permissions.All)
        {
            builder.AddPolicy(permission, p => p.RequireAuthenticatedUser().RequireClaim(Permissions.ClaimType, permission));
        }

        // Policies of several permissions: any of them, as PermissionRequirement does in the app.
        builder.AddPolicy(Permissions.ManageOrRestoreBackups,
            p => p.RequireAuthenticatedUser().RequireClaim(Permissions.ClaimType, Permissions.ManageBackups, Permissions.RestoreBackups));
        builder.AddPolicy(Permissions.ManageRolesOrMembers,
            p => p.RequireAuthenticatedUser().RequireClaim(Permissions.ClaimType, Permissions.ManageRoles, Permissions.ManageRoleMembers));

        services.AddScoped<PageAccess>();
        _services = services.BuildServiceProvider();
    }

    public void Dispose() => _services.Dispose();

    private static ClaimsPrincipal User(params string[] permissions) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "u1"), .. permissions.Select(p => new Claim(Permissions.ClaimType, p))], "test"));

    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

    private Task<bool> MayOpenAsync(ClaimsPrincipal user, string target) =>
        _services.CreateScope().ServiceProvider.GetRequiredService<PageAccess>().MayOpenAsync(user, target);

    [Theory]
    [InlineData("roles")]
    [InlineData("/roles")]
    [InlineData("roles/abc?tab=members#top")]
    public async Task Permitted_page(string target)
    {
        Assert.True(await MayOpenAsync(User(Permissions.ManageRoles), target));
        Assert.True(await MayOpenAsync(User(Permissions.ManageRoleMembers), target));
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("roles/new")]
    [InlineData("resources/5")]
    [InlineData("event-log?level=Error")]
    [InlineData("%72oles")]
    public async Task Forbidden_page(string target) => Assert.False(await MayOpenAsync(User(Permissions.ManageOpeningHours), target));

    [Theory]
    [InlineData("calendar")]
    [InlineData("account/manage")]
    public async Task Page_that_needs_only_sign_in(string target)
    {
        Assert.True(await MayOpenAsync(User(), target));
        Assert.False(await MayOpenAsync(Anonymous, target));
    }

    [Theory]
    [InlineData("")]
    [InlineData("account/login")]
    [InlineData("no-such-page")]
    [InlineData("roles/1/2/3")]
    public async Task Page_without_policy_or_unknown_path(string target) => Assert.True(await MayOpenAsync(Anonymous, target));

    /// <summary>The literal route wins over the parameter route of the same page family.</summary>
    [Fact]
    public async Task Literal_route_before_parameter()
    {
        Assert.True(await MayOpenAsync(User(Permissions.ManageEvents), "events/new"));
        Assert.True(await MayOpenAsync(User(), "events/5"));
        Assert.False(await MayOpenAsync(User(), "events/new"));
    }
}
