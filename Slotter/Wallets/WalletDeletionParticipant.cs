using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Wallets;

/// <summary>
/// A deleted account loses its wallet and transactions. Transactions it made on other wallets keep no acting user. Payment entries of
/// remaining bookings and registrations stay, so they keep their status.
/// </summary>
public sealed class WalletDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        await db.WalletTransactions.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.WalletTransactions.Where(t => t.ById == user.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.ById, (string?)null), ct);
    }
}
