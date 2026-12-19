using System.Globalization;
using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public class BookingPriceTests
{
    private static readonly DateTime Start = new(2027, 1, 4, 9, 0, 0);

    [Theory]
    [InlineData("0", "20", 36 * 60, "30")]
    [InlineData("0.5", "20", 12 * 60, "16")]
    [InlineData("0", "100", 8 * 60, "33.33")]
    [InlineData("1.5", "0", 90, "2.25")]
    [InlineData("0", "0.48", 15, "0.01")]
    [InlineData("0", "0.47", 15, "0")]
    [InlineData("0.02", "0", 15, "0.01")]
    public void Total_counts_a_day_as_24_hours_and_rounds_once(string perHour, string perDay, int minutes, string expected) =>
        Assert.Equal(D(expected), BookingPrice.For(D(perHour), D(perDay), Start, Start.AddMinutes(minutes)));

    [Theory]
    [InlineData("0", "0.48", 15, true)]
    [InlineData("0", "0.47", 15, false)]
    [InlineData("0.02", "0", 15, true)]
    [InlineData("0.01", "0", 15, false)]
    [InlineData("0.01", "0.24", 15, true)]
    public void Has_total_matches_a_total_above_zero(string perHour, string perDay, int minutes, bool expected)
    {
        var booking = new Booking { PricePerHour = D(perHour), PricePerDay = D(perDay), Start = Start, End = Start.AddMinutes(minutes) };
        Assert.Equal(expected, BookingPrice.HasTotal.Compile()(booking));
        Assert.Equal(expected, booking.Total > 0);
    }

    private static decimal D(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
}
