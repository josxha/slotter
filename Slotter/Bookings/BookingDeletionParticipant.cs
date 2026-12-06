using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Bookings;

/// <summary>
/// Bookings of a deleted account: bookings that have not started are deleted, freeing the resource. Started and past bookings are
/// deleted with "delete owned data", otherwise anonymized (<see cref="BookingAnonymizer"/>) and kept for statistics as
/// "deleted user". Bookings of events always stay: they belong to the event, not to the account. Foreign keys set the account to
/// null where it only booked for others, cancelled or changed.
/// </summary>
public sealed class BookingDeletionParticipant(LocalClock clock) : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        var now = clock.Now;
        var owned = db.Bookings.Where(b => b.UserId == user.Id && b.EventId == null);
        await owned.Where(b => b.Start > now).ExecuteDeleteAsync(ct);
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
