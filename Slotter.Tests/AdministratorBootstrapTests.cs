using Slotter.Authorization;
using Slotter.Data;
using Slotter.Roles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Slotter.Tests;

public sealed class AdministratorBootstrapTests() : RoleTestBase(withAdmin: false)
{
    private AdministratorBootstrap Bootstrap => Services.GetRequiredService<AdministratorBootstrap>();

    [Fact]
    public async Task FirstSignIn_BecomesAdministrator_SecondDoesNot()
    {
        AddUser("e");
        AddUser("f");

        Assert.True(await Bootstrap.TryAssignAsync("e"));
        Assert.False(await Bootstrap.TryAssignAsync("f"));

        Assert.True(await HasAsync("e", Permissions.ManageRoles));
        Assert.False(await HasAsync("f", Permissions.ManageRoles));
    }

    [Fact]
    public async Task ExistingInstallationWithoutAdministrator_NextSignInBecomesAdministrator()
    {
        AddUser("old1");
        AddUser("old2");

        Assert.True(await Bootstrap.TryAssignAsync("old2"));
        Assert.False(await Bootstrap.TryAssignAsync("old1"));
        Assert.Equal(1, (await Roles.ListAsync(As("old2"))).Single(r => r.IsSystem).UserCount);
    }

    [Fact]
    public async Task ConcurrentFirstSignIns_OnlyOneBecomesAdministrator()
    {
        // File database: each sign-in uses its own connection, as in production.
        using var file = new FileDatabase();
        await using (var db = file.Factory.CreateDbContext())
        {
            for (var i = 0; i < 8; i++)
            {
                TestUsers.AddUser(db, $"u{i}");
            }
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            new AdministratorBootstrap(file.Factory, NullLogger<AdministratorBootstrap>.Instance).TryAssignAsync($"u{i}"))));

        Assert.Single(results, r => r);
        await using var check = file.Factory.CreateDbContext();
        Assert.Equal(1, await check.UserRoles.CountAsync(ur => ur.RoleId == ApplicationRole.AdministratorId));
    }
}
