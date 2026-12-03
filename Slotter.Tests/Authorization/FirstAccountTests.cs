using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.Tests.Authorization;

public sealed class FirstAccountTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public async Task Migrated_database_contains_administrator_role()
    {
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role = await db.Roles.SingleAsync();
        Assert.Equal(("Administrator", "ADMINISTRATOR"), (role.Name, role.NormalizedName));
    }

    [Fact]
    public async Task First_account_becomes_administrator_second_gets_no_role()
    {
        var first = await _f.CreateUserAsync("jdoe");
        var second = await _f.CreateUserAsync("anna");
        Assert.True(await _f.IsInRoleAsync(first, Roles.Administrator));
        Assert.False(await _f.IsInRoleAsync(second, Roles.Administrator));
    }

    [Fact]
    public async Task First_account_with_password_becomes_administrator()
    {
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = "local@example.org", Email = "local@example.org" };
        Assert.True((await users.CreateAsync(user, "Passw0rd!x")).Succeeded);
        Assert.True(await _f.IsInRoleAsync(user, Roles.Administrator));
    }

    [Fact]
    public async Task New_account_in_installation_without_administrator_gets_no_role()
    {
        var first = await _f.CreateUserAsync("jdoe");
        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.UserRoles.ExecuteDeleteAsync();
        }

        var second = await _f.CreateUserAsync("anna");
        Assert.False(await _f.IsInRoleAsync(first, Roles.Administrator));
        Assert.False(await _f.IsInRoleAsync(second, Roles.Administrator));
    }

    [Fact]
    public async Task Last_administrator_account_cannot_be_deleted()
    {
        var admin = await _f.CreateUserAsync("jdoe");
        var other = await _f.CreateUserAsync("anna");
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var result = await users.DeleteAsync((await users.FindByIdAsync(admin.Id))!);
        Assert.Equal(RoleIssueCodes.LastAdministrator, Assert.Single(result.Errors).Code);
        Assert.True((await users.DeleteAsync((await users.FindByIdAsync(other.Id))!)).Succeeded);
    }
}
