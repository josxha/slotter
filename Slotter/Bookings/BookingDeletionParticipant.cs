using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Bookings;

/// <summary>
/// Deletes the bookings for a deleted account with "delete owned data", otherwise anonymizes them (<see cref="BookingAnonymizer"/>),
/// so kept bookings show "deleted user" and still block their resources. Bookings of events always stay: they belong to the event,
/// not to the account. Foreign keys set the account to null where it only booked for others, cancelled or changed.
/// </summary>
public sealed class BookingDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        var owned = db.Bookings.Where(b => b.UserId == user.Id && b.EventId == null);
        if (deleteOwnedData)
        {
            await owned.ExecuteDeleteAsync(ct);
        }
        else
        {
            await BookingAnonymizer.AnonymizeAsync(db, owned, ct);
        }
    }
}
