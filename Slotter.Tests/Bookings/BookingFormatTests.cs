using System.Globalization;
using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public sealed class BookingFormatTests
{
    [Fact]
    public void Booking_ending_at_midnight_shows_00_00()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de");
        try
        {
            Assert.Equal("Montag, 4. Januar 2027, 22:00–00:00", BookingFormat.Interval(new DateTime(2027, 1, 4, 22, 0, 0), new DateTime(2027, 1, 5)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
