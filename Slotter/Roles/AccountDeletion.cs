using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Roles;

public enum AccountDeletionStatus
{
    Deleted,
    NotFound,
    LastAdministrator
}

/// <summary>Deletes a user account unless it is the last member of "Administrator" (FR-014).</summary>
public sealed class AccountDeletion(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public async Task<AccountDeletionStatus> DeleteAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        // SQLite: BEGIN IMMEDIATE, so the check and the delete cannot interleave with a role removal.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await RoleService.IsLastAdministratorAsync(db, userId))
        {
            return AccountDeletionStatus.LastAdministrator;
        }

        // Logins, claims, tokens and role assignments are removed by the cascading foreign keys.
        var deleted = await db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
        await transaction.CommitAsync();
        return deleted > 0 ? AccountDeletionStatus.Deleted : AccountDeletionStatus.NotFound;
    }
}
