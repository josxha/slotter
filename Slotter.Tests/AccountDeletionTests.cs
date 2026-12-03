using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Roles;

namespace Slotter.Tests;

public sealed class AccountDeletionTests : RoleTestBase
{
    private AccountDeletion Deletion => new(Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>());

    [Fact]
    public async Task LastAdministrator_CannotDeleteOwnAccount()
    {
        Assert.Equal(AccountDeletionStatus.LastAdministrator, await Deletion.DeleteAsync(Admin));

        using var db = CreateDb();
        Assert.True(db.Users.Any(u => u.Id == Admin));
    }

    [Fact]
    public async Task Administrator_WithSecondMember_CanDeleteOwnAccount()
    {
        AddUser("c", roles: ApplicationRole.AdministratorId);

        Assert.Equal(AccountDeletionStatus.Deleted, await Deletion.DeleteAsync(Admin));

        using var db = CreateDb();
        Assert.False(db.Users.Any(u => u.Id == Admin));
        Assert.Equal(["c"], db.UserRoles.Where(ur => ur.RoleId == ApplicationRole.AdministratorId).Select(ur => ur.UserId).ToList());
    }

    [Fact]
    public async Task UnknownUser_ReturnsNotFound() =>
        Assert.Equal(AccountDeletionStatus.NotFound, await Deletion.DeleteAsync("nobody"));

    [Fact]
    public async Task ConcurrentDeleteAndRemoval_KeepOneAdministrator()
    {
        // Admins A and B: A deletes their account while B removes A... and A removes B. Repeated with a file
        // database so each operation has its own connection, as in production.
        for (var run = 0; run < 5; run++)
        {
            using var file = new FileDatabase();
            await using (var db = file.Factory.CreateDbContext())
            {
                TestUsers.AddUser(db, "a", roleIds: ApplicationRole.AdministratorId);
                TestUsers.AddUser(db, "b", roleIds: ApplicationRole.AdministratorId);
            }

            var roles = file.Services.GetRequiredService<RoleService>();
            var deletion = new AccountDeletion(file.Factory);
            await Task.WhenAll(
                Task.Run(() => deletion.DeleteAsync("a")),
                Task.Run(() => roles.RemoveFromRoleAsync(As("a"), "b", ApplicationRole.AdministratorId)));

            await using var check = file.Factory.CreateDbContext();
            Assert.Equal(1, await check.UserRoles.CountAsync(ur => ur.RoleId == ApplicationRole.AdministratorId));
        }
    }

    [Fact]
    public async Task ConcurrentRemovalOfLastTwoAdministrators_KeepsOne()
    {
        for (var run = 0; run < 5; run++)
        {
            using var file = new FileDatabase();
            await using (var db = file.Factory.CreateDbContext())
            {
                TestUsers.AddUser(db, "a", roleIds: ApplicationRole.AdministratorId);
                TestUsers.AddUser(db, "b", roleIds: ApplicationRole.AdministratorId);
            }

            var roles = file.Services.GetRequiredService<RoleService>();
            var results = await Task.WhenAll(
                Task.Run(() => roles.RemoveFromRoleAsync(As("a"), "a", ApplicationRole.AdministratorId)),
                Task.Run(() => roles.RemoveFromRoleAsync(As("b"), "b", ApplicationRole.AdministratorId)));

            Assert.Single(results, r => r.Succeeded);
        }
    }
}
