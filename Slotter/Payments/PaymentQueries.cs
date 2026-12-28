using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Payments;

/// <summary>Current payment status: the newest <see cref="Payment"/> of a booking or registration.</summary>
public static class PaymentQueries
{
    /// <summary>The newest entry of the booking; null if it has none (not paid).</summary>
    public static Task<Payment?> LatestOfBookingAsync(ApplicationDbContext db, int bookingId, CancellationToken ct) =>
        db.Payments.AsNoTracking().Where(p => p.BookingId == bookingId).OrderByDescending(p => p.Id).FirstOrDefaultAsync(ct);

    /// <summary>The newest entry of the registration; null if it has none (not paid).</summary>
    public static Task<Payment?> LatestOfRegistrationAsync(ApplicationDbContext db, int registrationId, CancellationToken ct) =>
        db.Payments.AsNoTracking().Where(p => p.EventRegistrationId == registrationId).OrderByDescending(p => p.Id).FirstOrDefaultAsync(ct);

    /// <summary>Paid time of each paid registration of <paramref name="registrationIds"/>.</summary>
    public static async Task<Dictionary<int, DateTime>> PaidRegistrationsAsync(ApplicationDbContext db, IReadOnlyCollection<int> registrationIds,
        CancellationToken ct)
    {
        var latest = await db.Payments.AsNoTracking()
            .Where(p => p.EventRegistrationId != null && registrationIds.Contains(p.EventRegistrationId.Value))
            .GroupBy(p => p.EventRegistrationId!.Value)
            .Select(g => g.OrderByDescending(p => p.Id).First())
            .ToListAsync(ct);
        return latest.Where(p => p.Status == PaymentStatus.Paid).ToDictionary(p => p.EventRegistrationId!.Value, p => p.At);
    }

    /// <summary>Latest entry of each booking of <paramref name="bookingIds"/> that has one.</summary>
    public static async Task<Dictionary<int, Payment>> LatestOfBookingsAsync(ApplicationDbContext db, IReadOnlyCollection<int> bookingIds,
        CancellationToken ct) =>
        (await db.Payments.AsNoTracking()
            .Where(p => p.BookingId != null && bookingIds.Contains(p.BookingId.Value))
            .GroupBy(p => p.BookingId!.Value)
            .Select(g => g.OrderByDescending(p => p.Id).First())
            .ToListAsync(ct))
        .ToDictionary(p => p.BookingId!.Value);

    /// <summary>Bookings whose newest entry is <see cref="PaymentStatus.Paid"/>.</summary>
    public static IQueryable<int> PaidBookingIds(ApplicationDbContext db) =>
        db.Payments.Where(p => p.BookingId != null
                               && p.Status == PaymentStatus.Paid
                               && !db.Payments.Any(q => q.BookingId == p.BookingId && q.Id > p.Id))
            .Select(p => p.BookingId!.Value);

    /// <summary>Bookings whose newest entry has a wallet sum above 0 ("paid from the wallet").</summary>
    public static IQueryable<int> WalletPaidBookingIds(ApplicationDbContext db) =>
        db.Payments.Where(p => p.BookingId != null
                               && p.WalletAmount > 0
                               && !db.Payments.Any(q => q.BookingId == p.BookingId && q.Id > p.Id))
            .Select(p => p.BookingId!.Value);
}
