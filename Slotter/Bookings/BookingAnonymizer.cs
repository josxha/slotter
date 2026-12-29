using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Bookings;

/// <summary>
/// Removes every link to a person and all free text from bookings: users, note, lent devices, attribute and field values and history.
/// A loan without a resource, named after its devices, gets the name <see cref="AnonymousLoanName"/>. Resources, options, interval,
/// price and status stay for usage statistics. Used by account deletion and data cleanup.
/// </summary>
public static class BookingAnonymizer
{
    /// <summary>Name of an anonymized loan without a resource.</summary>
    public const string AnonymousLoanName = "–";

    private static readonly List<string> NoDevices = [];

    /// <summary>Bookings that still hold personal data.</summary>
    public static IQueryable<Booking> WithPersonalData(ApplicationDbContext db, IQueryable<Booking> bookings) =>
        bookings.Where(b => b.UserId != null || b.BookedById != null || b.CancelledById != null || b.ChangedById != null || b.CompletedById != null || b.Note != null
                            || b.HandedOverById != null || b.Devices != NoDevices
                            || db.BookingAttributeValues.Any(v => v.BookingId == b.Id)
                            || db.BookingFieldValues.Any(v => v.BookingId == b.Id) || db.BookingChanges.Any(c => c.BookingId == b.Id)
                            || db.Payments.Any(p => p.BookingId == b.Id && p.ById != null));

    /// <summary>Anonymizes the bookings that still hold personal data; returns their number. Call inside a transaction.</summary>
    public static async Task<int> AnonymizeAsync(ApplicationDbContext db, IQueryable<Booking> bookings, CancellationToken ct)
    {
        var ids = await WithPersonalData(db, bookings).Select(b => b.Id).ToListAsync(ct);
        if (ids.Count == 0)
        {
            return 0;
        }

        await db.BookingChanges.Where(c => ids.Contains(c.BookingId)).ExecuteDeleteAsync(ct);
        await db.BookingAttributeValues.Where(v => ids.Contains(v.BookingId)).ExecuteDeleteAsync(ct);
        await db.BookingFieldValues.Where(v => ids.Contains(v.BookingId)).ExecuteDeleteAsync(ct);
        // The payment status stays; only the acting users go.
        await db.Payments.Where(p => p.BookingId != null && ids.Contains(p.BookingId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ById, (string?)null), ct);
        await db.Bookings.Where(b => ids.Contains(b.Id)).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.UserId, (string?)null)
            .SetProperty(b => b.BookedById, (string?)null)
            .SetProperty(b => b.CancelledById, (string?)null)
            .SetProperty(b => b.ChangedById, (string?)null)
            .SetProperty(b => b.CompletedById, (string?)null)
            .SetProperty(b => b.Note, (string?)null)
            .SetProperty(b => b.HandedOverById, (string?)null)
            .SetProperty(b => b.Devices, NoDevices)
            .SetProperty(b => b.ResourceName, b => b.ResourceId == null ? AnonymousLoanName : b.ResourceName), ct);
        return ids.Count;
    }
}
