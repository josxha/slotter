using Slotter.OpeningHours;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.OpeningHours;

public class OpeningHoursCalculatorTests
{
    private static List<TimeWindow> Day(OpeningHoursSchedule s, string date) =>
        OpeningHoursCalculator.GetDay(s, D(date)).Windows.ToList();

    [Fact]
    public void Several_windows_on_one_day()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "13:15").Open(DayOfWeek.Monday, "13:45", "18:30");
        Assert.Equal([W("12:30", "13:15"), W("13:45", "18:30")], Day(lab, "2027-03-01"));
    }

    [Fact]
    public void Weekday_without_windows_is_closed()
    {
        var lab = Schedule("Lab").OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "09:00", "17:00");
        Assert.True(OpeningHoursCalculator.GetDay(lab, D("2027-03-06")).IsClosed); // Saturday
    }

    [Fact]
    public void Validity_period_limits_opening()
    {
        var s = Schedule("S").Open(DayOfWeek.Monday, "09:00", "17:00");
        s.ValidFrom = D("2027-03-01");
        s.ValidUntil = D("2027-07-31");

        Assert.Empty(Day(s, "2027-02-22"));
        Assert.Equal([W("09:00", "17:00")], Day(s, "2027-03-01"));
        Assert.Empty(Day(s, "2027-08-02"));
    }

    [Fact]
    public void Open_ended_validity()
    {
        var s = Schedule("S").Open(DayOfWeek.Monday, "09:00", "17:00");
        s.ValidFrom = D("2027-03-01");
        Assert.Equal([W("09:00", "17:00")], Day(s, "2030-01-07"));
    }

    [Fact]
    public void Holiday_closes_and_returns_reason()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "18:30").Closed("Easter Monday", D("2027-03-29"));
        var day = OpeningHoursCalculator.GetDay(lab, D("2027-03-29"));
        Assert.True(day.IsClosed);
        Assert.Equal("Easter Monday", day.ExceptionReason);
    }

    [Fact]
    public void Deviating_hours_replace_weekly_windows()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Friday, "12:30", "15:30").Special("Open day", D("2027-05-07"), D("2027-05-07"), ("10:00", "18:00"));
        var day = OpeningHoursCalculator.GetDay(lab, D("2027-05-07"));
        Assert.Equal([W("10:00", "18:00")], day.Windows);
        Assert.Equal("Open day", day.ExceptionReason);
    }

    [Fact]
    public void Open_exceptions_on_the_same_date_add_up()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Wednesday, "12:00", "18:00")
            .Special("Late session", D("2026-12-09"), D("2026-12-09"), ("23:00", "24:00"))
            .Special("Team event", D("2026-12-09"), D("2026-12-09"), ("00:00", "00:03"));
        var day = OpeningHoursCalculator.GetDay(lab, D("2026-12-09"));
        Assert.Equal([W("00:00", "00:03"), W("23:00", "24:00")], day.Windows);
        Assert.Equal("Team event, Late session", day.ExceptionReason);
    }

    [Fact]
    public void Touching_exceptions_merge()
    {
        var lab = Schedule("Lab")
            .Special("Morning", D("2026-12-09"), D("2026-12-09"), ("10:00", "12:00"))
            .Special("Afternoon", D("2026-12-09"), D("2026-12-09"), ("12:00", "14:00"));
        Assert.Equal([W("10:00", "14:00")], OpeningHoursCalculator.GetDay(lab, D("2026-12-09")).Windows);
    }

    [Fact]
    public void Single_day_inside_a_range_adds_its_windows()
    {
        var lab = Schedule("Lab")
            .Special("Summer", D("2027-08-01"), D("2027-08-31"), ("10:00", "14:00"))
            .Special("Open day", D("2027-08-15"), D("2027-08-15"), ("16:00", "20:00"));
        var day = OpeningHoursCalculator.GetDay(lab, D("2027-08-15"));
        Assert.Equal([W("10:00", "14:00"), W("16:00", "20:00")], day.Windows);
        Assert.Equal("Summer, Open day", day.ExceptionReason);
        Assert.Equal([W("10:00", "14:00")], OpeningHoursCalculator.GetDay(lab, D("2027-08-16")).Windows);
    }

    [Fact]
    public void Exception_over_date_range()
    {
        var lab = Schedule("Lab").OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:30", "18:30").Closed("Christmas break", D("2027-12-23"), D("2028-01-06"));
        for (var d = D("2027-12-23"); d <= D("2028-01-06"); d = d.AddDays(1))
        {
            Assert.True(OpeningHoursCalculator.GetDay(lab, d).IsClosed);
        }

        Assert.False(OpeningHoursCalculator.GetDay(lab, D("2028-01-07")).IsClosed);
    }

    [Fact]
    public void Exception_on_normally_closed_day()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "18:30").Special("Long night", D("2027-06-12"), D("2027-06-12"), ("18:00", "23:00"));
        Assert.Equal([W("18:00", "23:00")], Day(lab, "2027-06-12"));
    }

    [Fact]
    public void Exception_outside_validity_has_no_effect()
    {
        var s = Schedule("S").Special("Late", D("2027-08-05"), D("2027-08-05"), ("10:00", "12:00"));
        s.ValidUntil = D("2027-07-31");
        Assert.Empty(Day(s, "2027-08-05"));
    }

    [Fact]
    public void Lab_limited_by_building()
    {
        var building = Schedule("Building").Open(DayOfWeek.Monday, "07:00", "18:00");
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "18:30").WithParent(building);
        Assert.Equal([W("12:30", "18:00")], Day(lab, "2027-03-01"));
    }

    [Fact]
    public void Building_holiday_closes_lab_with_reason()
    {
        var building = Schedule("Building").OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "07:00", "20:00").Closed("Christmas break", D("2027-12-23"), D("2028-01-06"));
        var lab = Schedule("Lab").OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:30", "18:30").WithParent(building);
        var day = OpeningHoursCalculator.GetDay(lab, D("2027-12-27"));
        Assert.True(day.IsClosed);
        Assert.Equal("Christmas break", day.ExceptionReason);
    }

    [Fact]
    public void Window_split_by_parent()
    {
        var building = Schedule("Building").Open(DayOfWeek.Monday, "07:00", "12:00").Open(DayOfWeek.Monday, "13:00", "20:00");
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "10:00", "15:00").WithParent(building);
        Assert.Equal([W("10:00", "12:00"), W("13:00", "15:00")], Day(lab, "2027-03-01"));
    }

    [Fact]
    public void Parent_limit_applies_recursively()
    {
        var campus = Schedule("Campus").Open(DayOfWeek.Monday, "08:00", "16:00");
        var building = Schedule("Building").Open(DayOfWeek.Monday, "07:00", "18:00").WithParent(campus);
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "18:30").WithParent(building);
        Assert.Equal([W("12:30", "16:00")], Day(lab, "2027-03-01"));
    }

    [Fact]
    public void Adjacent_windows_merged()
    {
        var s = Schedule("S").Open(DayOfWeek.Monday, "09:00", "12:00").Open(DayOfWeek.Monday, "12:00", "14:00");
        Assert.Equal([W("09:00", "14:00")], Day(s, "2027-03-01"));
    }

    [Fact]
    public void Interval_inside_one_window()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "18:00");
        Assert.True(OpeningHoursCalculator.IsWithinOpeningHours(lab, T("2027-03-01 13:00"), T("2027-03-01 15:00")));
    }

    [Fact]
    public void Interval_crossing_closed_gap()
    {
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "13:15").Open(DayOfWeek.Monday, "13:45", "18:30");
        Assert.False(OpeningHoursCalculator.IsWithinOpeningHours(lab, T("2027-03-01 13:00"), T("2027-03-01 14:00")));
    }

    [Fact]
    public void Interval_across_midnight()
    {
        var s = Schedule("S");
        s.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Friday, StartMinute = M("18:00"), EndMinute = 1440 });
        s.Open(DayOfWeek.Saturday, "00:00", "02:00");
        Assert.True(OpeningHoursCalculator.IsWithinOpeningHours(s, T("2027-03-05 23:00"), T("2027-03-06 01:00")));
        Assert.False(OpeningHoursCalculator.IsWithinOpeningHours(s, T("2027-03-05 23:00"), T("2027-03-06 03:00")));
    }

    [Fact]
    public void Interval_ending_at_midnight()
    {
        var s = Schedule("S");
        s.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Friday, StartMinute = M("18:00"), EndMinute = 1440 });
        Assert.True(OpeningHoursCalculator.IsWithinOpeningHours(s, T("2027-03-05 22:00"), T("2027-03-06 00:00")));
    }

    [Fact]
    public void Empty_interval_is_not_inside()
    {
        var s = Schedule("S").Open(DayOfWeek.Monday, "09:00", "17:00");
        Assert.False(OpeningHoursCalculator.IsWithinOpeningHours(s, T("2027-03-01 10:00"), T("2027-03-01 10:00")));
    }

    [Fact]
    public void Daylight_saving_day_uses_local_wall_clock_times()
    {
        // 2027-03-28 is the Sunday on which daylight saving time starts in Europe/Berlin.
        var s = Schedule("S").Open(DayOfWeek.Sunday, "10:00", "14:00");
        Assert.Equal([W("10:00", "14:00")], Day(s, "2027-03-28"));
        Assert.True(OpeningHoursCalculator.IsWithinOpeningHours(s, T("2027-03-28 10:00"), T("2027-03-28 14:00")));
    }
}

public class OpeningHoursCalculatorReasonTests
{
    [Fact]
    public void Parent_reason_not_returned_outside_own_validity()
    {
        var building = Schedule("Building").Open(DayOfWeek.Monday, "07:00", "18:00").Closed("Christmas break", D("2027-12-23"), D("2028-01-06"));
        var lab = Schedule("Lab").Open(DayOfWeek.Monday, "12:30", "18:30").WithParent(building);
        lab.ValidUntil = D("2027-12-01");

        var day = OpeningHoursCalculator.GetDay(lab, D("2027-12-27"));

        Assert.True(day.IsClosed);
        Assert.Null(day.ExceptionReason);
    }
}
