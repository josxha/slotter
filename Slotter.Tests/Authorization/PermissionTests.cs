using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.Tests.Authorization;

public sealed class PermissionTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private ApplicationUser _admin = null!;

    public void Dispose() => _f.Dispose();

    private async Task InitAsync() => _admin = await _f.CreateUserAsync("admin");

    private async Task<bool> AllowedAsync(IServiceScope scope, ApplicationUser user, string permission) =>
        (await scope.ServiceProvider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(AccessControlFixture.Principal(user), permission)).Succeeded;

    private async Task<string> CreateRoleAsync(string name, params string[] permissions)
    {
        using var scope = _f.Services.CreateScope();
        var result = await _f.Roles(scope).SaveAsync(AccessControlFixture.Principal(_admin), null, name, permissions);
        Assert.True(result.Succeeded);
        return result.Id!;
    }

    private async Task AddAsync(string roleId, ApplicationUser user)
    {
        using var scope = _f.Services.CreateScope();
        Assert.True((await _f.Roles(scope).AddMemberAsync(AccessControlFixture.Principal(_admin), roleId, user.Id)).Succeeded);
    }

    [Fact]
    public async Task Administrator_holds_every_permission()
    {
        await InitAsync();
        using var scope = _f.Services.CreateScope();
        foreach (var permission in Permissions.All)
        {
            Assert.True(await AllowedAsync(scope, _admin, permission));
        }
    }

    [Fact]
    public async Task User_without_roles_has_no_permission()
    {
        await InitAsync();
        var user = await _f.CreateUserAsync("jdoe");
        using var scope = _f.Services.CreateScope();
        foreach (var permission in Permissions.All)
        {
            Assert.False(await AllowedAsync(scope, user, permission));
        }
    }

    [Fact]
    public async Task Permissions_are_the_union_of_roles()
    {
        await InitAsync();
        var user = await _f.CreateUserAsync("jdoe");
        await AddAsync(await CreateRoleAsync("A", Permissions.ManageOpeningHours), user);
        using (var scope = _f.Services.CreateScope())
        {
            Assert.True(await AllowedAsync(scope, user, Permissions.ManageOpeningHours));
            Assert.False(await AllowedAsync(scope, user, Permissions.ManageRoles));
        }

        await AddAsync(await CreateRoleAsync("B", Permissions.ManageRoles), user);
        using (var scope = _f.Services.CreateScope())
        {
            Assert.True(await AllowedAsync(scope, user, Permissions.ManageOpeningHours));
            Assert.True(await AllowedAsync(scope, user, Permissions.ManageRoles));
        }
    }

    [Fact]
    public async Task Removed_permission_applies_in_open_scope_after_cache_lifetime()
    {
        await InitAsync();
        var user = await _f.CreateUserAsync("jdoe");
        var roleId = await CreateRoleAsync("A", Permissions.ManageOpeningHours);
        await AddAsync(roleId, user);

        using var circuit = _f.Services.CreateScope();
        Assert.True(await AllowedAsync(circuit, user, Permissions.ManageOpeningHours));

        using (var scope = _f.Services.CreateScope())
        {
            Assert.True((await _f.Roles(scope).SaveAsync(AccessControlFixture.Principal(_admin), roleId, "A", [])).Succeeded);
        }

        Assert.True(await AllowedAsync(circuit, user, Permissions.ManageOpeningHours)); // cached
        _f.Time.Advance(PermissionCache.Lifetime);
        Assert.False(await AllowedAsync(circuit, user, Permissions.ManageOpeningHours));
    }

    [Fact]
    public async Task Granted_role_applies_to_next_request()
    {
        await InitAsync();
        var user = await _f.CreateUserAsync("jdoe");
        using (var scope = _f.Services.CreateScope())
        {
            Assert.False(await AllowedAsync(scope, user, Permissions.ManageOpeningHours));
        }

        await AddAsync(await CreateRoleAsync("A", Permissions.ManageOpeningHours), user);
        using (var scope = _f.Services.CreateScope())
        {
            Assert.True(await AllowedAsync(scope, user, Permissions.ManageOpeningHours));
        }
    }

    [Fact]
    public async Task Anonymous_is_denied()
    {
        using var scope = _f.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(new System.Security.Claims.ClaimsPrincipal(), Permissions.ManageRoles);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Can_book_requires_book_resources_or_book_for_others()
    {
        await InitAsync();
        var max = await _f.CreateUserAsync("max");
        var jdoe = await _f.CreateUserAsync("jdoe");
        var assistant = await _f.CreateUserAsync("assistant");
        await AddAsync(await CreateRoleAsync("Member", Permissions.BookResources), jdoe);
        await AddAsync(await CreateRoleAsync("Staff", Permissions.BookForOthers), assistant);

        using var scope = _f.Services.CreateScope();
        Assert.False(await AllowedAsync(scope, max, Policies.CanBook));
        Assert.True(await AllowedAsync(scope, jdoe, Policies.CanBook));
        Assert.True(await AllowedAsync(scope, assistant, Policies.CanBook));
        Assert.True(await AllowedAsync(scope, _admin, Policies.CanBook));
    }
}
