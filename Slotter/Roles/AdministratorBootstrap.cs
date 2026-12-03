using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Roles;

/// <summary>Makes the signing-in user an administrator while "Administrator" has no members (FR-016).</summary>
public sealed class AdministratorBootstrap(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ILogger<AdministratorBootstrap> logger)
{
    public async Task<bool> TryAssignAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        // Cheap check first; the transaction below repeats it.
        if (await HasMembersAsync(db))
        {
            return false;
        }

        // SQLite: BEGIN IMMEDIATE serializes concurrent first sign-ins.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await HasMembersAsync(db))
        {
            return false;
        }

        db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = ApplicationRole.AdministratorId });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        logger.LogWarning("User {UserId} became administrator: role Administrator had no members.", userId);
        return true;
    }

    private static Task<bool> HasMembersAsync(ApplicationDbContext db) =>
        db.UserRoles.AnyAsync(ur => ur.RoleId == ApplicationRole.AdministratorId);
}
