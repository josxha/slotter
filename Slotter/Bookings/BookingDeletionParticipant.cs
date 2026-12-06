using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Bookings;

/// <summary>
/// Deletes the bookings for a deleted account with "delete owned data". Otherwise the foreign keys set the user, booking user,
/// cancelling and changing user to null, so kept bookings show "deleted user" and still block their resources. Bookings of events
/// always stay: they belong to the event, not to the account.
/// </summary>
public sealed class BookingDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        if (deleteOwnedData)
        {
            await db.Bookings.Where(b => b.UserId == user.Id && b.EventId == null).ExecuteDeleteAsync(ct);
        }
    }
}
