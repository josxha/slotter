using Slotter.Bookables;

namespace Slotter.Bookings;

/// <summary>Rules of loans (spec lending) without database access. Times are local.</summary>
public static class LoanRules
{
    /// <summary>Trimmed devices without empty lines.</summary>
    public static List<string> CleanDevices(IEnumerable<string?>? devices) =>
        (devices ?? []).Select(d => d?.Trim() ?? "").Where(d => d.Length > 0).ToList();

    /// <summary>Problems of cleaned <paramref name="devices"/>; with <paramref name="required"/> at least one device is needed.</summary>
    public static List<BookingProblem> CheckDevices(IReadOnlyCollection<string> devices, bool required)
    {
        var problems = new List<BookingProblem>();
        if (required && devices.Count == 0)
        {
            problems.Add(new(BookingProblemCode.DevicesRequired, Field: BookingFields.Devices));
        }

        if (devices.Count > Booking.MaxDevices)
        {
            problems.Add(new(BookingProblemCode.DevicesTooMany, Field: BookingFields.Devices, Count: Booking.MaxDevices));
        }

        if (devices.Any(d => d.Length > Booking.DeviceMaxLength))
        {
            problems.Add(new(BookingProblemCode.DeviceTooLong, Field: BookingFields.Devices, Count: Booking.DeviceMaxLength));
        }

        return problems;
    }

    /// <summary>Name of a loan without a resource: its devices, cut to the length of a resource name.</summary>
    public static string NameOf(IReadOnlyCollection<string> devices)
    {
        var name = string.Join(", ", devices);
        return name.Length <= Resource.NameMaxLength ? name : name[..(Resource.NameMaxLength - 1)] + "…";
    }

    /// <summary>A manual price or added amount: at least 0, at most 2 decimals.</summary>
    public static bool IsValidAmount(decimal? amount) => amount is null || ResourceRules.IsValidPrice(amount.Value);

    /// <summary>Hand-over is allowed from the local day of the start until the end.</summary>
    public static BookingProblem? HandOverProblem(Booking booking, DateTime now) => booking switch
    {
        { IsLoan: false } => new(BookingProblemCode.NotALoan),
        { IsCancelled: true } => new(BookingProblemCode.Cancelled),
        { HandedOverAt: not null } or { IsCompleted: true } => new(BookingProblemCode.AlreadyHandedOver),
        _ when now >= booking.End => new(BookingProblemCode.Ended),
        _ when now.Date < booking.Start.Date => new(BookingProblemCode.LoanStartsLater),
        _ => null,
    };

    /// <summary>An extension to <paramref name="newEnd"/> is allowed before the end of a loan that is not returned or cancelled.</summary>
    public static BookingProblem? ExtendProblem(Booking booking, DateTime newEnd, DateTime now) => booking switch
    {
        { IsLoan: false } => new(BookingProblemCode.NotALoan),
        { IsCancelled: true } => new(BookingProblemCode.Cancelled),
        { IsCompleted: true } => new(BookingProblemCode.AlreadyCompleted),
        _ when now >= booking.End => new(BookingProblemCode.LoanEnded),
        _ when newEnd <= booking.End => new(BookingProblemCode.EndNotLater, Field: BookingFields.Interval),
        _ => null,
    };

    /// <summary>
    /// Late fee for a loan that ended at <paramref name="end"/> and was returned at <paramref name="returned"/>: 0 if returned in time or without
    /// a late fee. An amount counts per started unit; a factor multiplies the price of the overdue time at <paramref name="rates"/>, the time
    /// rounded up to <paramref name="slotMinutes"/>. Rounded to 2 decimals.
    /// </summary>
    public static decimal LateFee(LateFeeKind kind, decimal fee, PriceUnit unit, PriceRates rates, int slotMinutes, DateTime end, DateTime returned)
    {
        if (returned <= end || kind == LateFeeKind.None)
        {
            return 0m;
        }

        var overdue = (returned - end).TotalMinutes;
        if (kind == LateFeeKind.Amount)
        {
            var unitMinutes = unit switch
            {
                PriceUnit.Day => BookingPrice.MinutesPerDay,
                PriceUnit.Week => BookingPrice.MinutesPerWeek,
                _ => 60,
            };
            return decimal.Round(fee * (decimal)Math.Ceiling(overdue / unitMinutes), 2, MidpointRounding.AwayFromZero);
        }

        var slot = Math.Max(1, slotMinutes);
        var charged = Math.Ceiling(overdue / slot) * slot;
        return decimal.Round(fee * BookingPrice.For(rates, end, end.AddMinutes(charged)), 2, MidpointRounding.AwayFromZero);
    }
}
