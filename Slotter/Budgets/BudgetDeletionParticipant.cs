using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Budgets;

/// <summary>
/// A deleted account leaves the members of all budgets; budgets it owns or created stay and show "deleted user". Charges follow their
/// booking or registration (see the booking and registration participants).
/// </summary>
public sealed class BudgetDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        await db.BudgetMembers.Where(m => m.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.Budgets.Where(p => p.OwnerId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.OwnerId, (string?)null), ct);
        await db.Budgets.Where(p => p.CreatedById == user.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.CreatedById, (string?)null), ct);
    }
}
