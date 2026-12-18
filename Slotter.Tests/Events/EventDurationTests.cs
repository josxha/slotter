using Slotter.Events;

namespace Slotter.Tests.Events;

public class EventDurationTests
{
    private static readonly DateTime Monday = new(2026, 1, 5);

    private static DateTime At(int day, int hour, int minute = 0) => Monday.AddDays(day).AddHours(hour).AddMinutes(minute);

    [Fact]
    public void Moving_the_start_date_moves_the_end() =>
        Assert.Equal((At(2, 9), At(2, 11)), EventDuration.MoveStart(At(0, 9), At(0, 11), At(2, 9)));

    [Fact]
    public void Moving_the_start_time_moves_the_end() =>
        Assert.Equal((At(0, 10, 30), At(0, 12, 30)), EventDuration.MoveStart(At(0, 9), At(0, 11), At(0, 10, 30)));

    [Fact]
    public void An_end_before_the_start_moves_the_start() =>
        Assert.Equal((At(0, 6), At(0, 8)), EventDuration.MoveEnd(At(0, 9), At(0, 11), At(0, 8)));

    [Fact]
    public void A_later_end_keeps_the_start() =>
        Assert.Equal((At(0, 9), At(0, 12)), EventDuration.MoveEnd(At(0, 9), At(0, 11), At(0, 12)));

    [Fact]
    public void An_end_equal_to_the_start_keeps_the_start() =>
        Assert.Equal((At(0, 9), At(0, 9)), EventDuration.MoveEnd(At(0, 9), At(0, 11), At(0, 9)));

    [Fact]
    public void An_invalid_previous_period_keeps_the_other_value()
    {
        Assert.Equal((At(0, 10), At(0, 8)), EventDuration.MoveStart(At(0, 9), At(0, 8), At(0, 10)));
        Assert.Equal((At(0, 9), At(0, 7)), EventDuration.MoveEnd(At(0, 9), At(0, 8), At(0, 7)));
    }
}
