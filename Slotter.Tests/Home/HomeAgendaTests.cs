using System.Globalization;
using Slotter.Home;

namespace Slotter.Tests.Home;

public class HomeAgendaTests
{
    private static readonly DateTime Now = new(2027, 1, 4, 9, 0, 0);

    private static AgendaItem Item(string title, DateTime start, DateTime end, AgendaKind kind = AgendaKind.Booking) =>
        new(kind, title, start, end, "bookings/1");

    [Fact]
    public void Groups_by_day_within_four_weeks()
    {
        var items = new[]
        {
            Item("Later today", Now.AddHours(4), Now.AddHours(5)),
            Item("Running since yesterday", Now.AddDays(-1), Now.AddHours(1)),
            Item("Ended", Now.AddHours(-2), Now.AddHours(-1)),
            Item("Introduction", Now.AddDays(3), Now.AddDays(3).AddHours(2), AgendaKind.Registered),
            Item("Last day", Now.Date.AddDays(27).AddHours(10), Now.Date.AddDays(27).AddHours(11), AgendaKind.Open),
            Item("Too late", Now.Date.AddDays(28), Now.Date.AddDays(28).AddHours(1)),
        };

        var days = HomeAgenda.Build(items, Now);

        Assert.Equal([(new DateOnly(2027, 1, 4), new[] { "Running since yesterday", "Later today" }),
                (new DateOnly(2027, 1, 7), new[] { "Introduction" }), (new DateOnly(2027, 1, 31), new[] { "Last day" })],
            days.Select(d => (d.Date, d.Items.Select(i => i.Title).ToArray())));
    }

    private static readonly CultureInfo German = new("de");

    [Theory]
    [InlineData("2027-01-04 10:00", "2027-01-04 11:00", "10:00–11:00")]
    [InlineData("2027-01-03 20:00", "2027-01-04 11:00", "03.01.2027 20:00–11:00")]
    [InlineData("2027-01-04 20:00", "2027-01-05 00:00", "20:00–00:00")]
    [InlineData("2027-01-04 10:00", "2027-01-06 12:00", "10:00–06.01.2027 12:00")]
    public void Times_show_the_date_only_for_other_days(string start, string end, string expected)
    {
        var item = Item("Laser cutter", DateTime.Parse(start, CultureInfo.InvariantCulture), DateTime.Parse(end, CultureInfo.InvariantCulture));

        Assert.Equal(expected, HomeAgenda.Times(item, new DateOnly(2027, 1, 4), German));
    }
}
