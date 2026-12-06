using Slotter.Components.Pages.OpeningHours;
using Slotter.OpeningHours;

namespace Slotter.Tests.Components;

public class ScheduleFormTests
{
    private static WindowForm Window(int startHour, int startMinute, int endHour, int endMinute) =>
        new() { Start = new TimeSpan(startHour, startMinute, 0), End = new TimeSpan(endHour, endMinute, 0) };

    [Fact]
    public void Closing_a_day_removes_its_windows_and_opening_adds_an_empty_one()
    {
        var form = new ScheduleForm();
        form.SetOpen(DayOfWeek.Monday, true);
        Assert.Single(form.Days[DayOfWeek.Monday].Windows);

        form.Days[DayOfWeek.Monday].Windows[0] = Window(9, 0, 12, 0);
        form.SetOpen(DayOfWeek.Monday, false);
        Assert.Empty(form.Days[DayOfWeek.Monday].Windows);
        Assert.Empty(form.ToSchedule().WeeklyWindows);
    }

    [Fact]
    public void Copy_of_a_schedule_is_unsaved_with_new_name_and_same_hours()
    {
        var source = new ScheduleForm { Id = 3, Name = "Lab", ParentId = 1, Color = ScheduleColor.Blue, ValidFrom = new DateTime(2027, 1, 1) };
        source.SetOpen(DayOfWeek.Monday, true);
        source.Days[DayOfWeek.Monday].Windows[0] = Window(9, 0, 12, 0);
        var schedule = source.ToSchedule();

        var copy = ScheduleForm.CopyOf(schedule, "Lab (copy)");

        Assert.Equal((0, "Lab (copy)", 1, ScheduleColor.Blue, new DateTime(2027, 1, 1)), (copy.Id, copy.Name, copy.ParentId, copy.Color, copy.ValidFrom));
        Assert.Equal(9 * 60, copy.ToSchedule().WindowsOf(DayOfWeek.Monday).Single().StartMinute);
    }

    [Fact]
    public void Copy_to_other_days_copies_windows_independently()
    {
        var form = new ScheduleForm();
        form.SetOpen(DayOfWeek.Monday, true);
        form.Days[DayOfWeek.Monday].Windows[0] = Window(12, 30, 13, 15);
        form.Days[DayOfWeek.Monday].Windows.Add(Window(13, 45, 18, 30));

        form.CopyTo(DayOfWeek.Monday, [DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday]);
        form.Days[DayOfWeek.Monday].Windows[0].Start = new TimeSpan(12, 0, 0);

        var schedule = form.ToSchedule();
        Assert.Equal(8, schedule.WeeklyWindows.Count);
        Assert.Equal(12 * 60 + 30, schedule.WindowsOf(DayOfWeek.Tuesday).Min(w => w.StartMinute));
    }

    [Fact]
    public void End_midnight_means_end_of_day_unless_start_is_midnight()
    {
        Assert.Equal(1440, Window(18, 0, 0, 0).EndMinute);
        var allZero = Window(0, 0, 0, 0);
        Assert.Equal(0, allZero.EndMinute);
        Assert.False(new TimeWindow(allZero.StartMinute, allZero.EndMinute).IsValid);
    }

    [Fact]
    public void Incomplete_windows_reported_for_days_and_exceptions()
    {
        var form = new ScheduleForm();
        form.SetOpen(DayOfWeek.Friday, true);
        var exception = new ExceptionForm { StartDate = new DateTime(2027, 5, 7), Reason = "Open day", IsClosed = false };
        exception.Windows.Add(Window(10, 0, 12, 0));
        exception.Windows.Add(new WindowForm { Start = new TimeSpan(13, 0, 0) });
        form.Exceptions.Add(exception);

        var issues = form.IncompleteWindows();

        Assert.All(issues, i => Assert.Equal(ScheduleIssueCodes.TimeMissing, i.Code));
        Assert.Equal([ScheduleFields.Weekday(DayOfWeek.Friday), ScheduleFields.Exception(0)], issues.Select(i => i.Field));
    }

    [Fact]
    public void Exception_without_end_date_covers_one_day()
    {
        var form = new ScheduleForm();
        form.Exceptions.Add(new ExceptionForm { StartDate = new DateTime(2027, 5, 1), Reason = "Labour Day" });
        var ex = Assert.Single(form.ToSchedule().Exceptions);
        Assert.Equal(ex.StartDate, ex.EndDate);
        Assert.True(ex.IsClosed);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Team event", true)]
    public void Exception_needs_a_reason(string reason, bool expected) =>
        Assert.Equal(expected, new ExceptionForm { Reason = reason }.HasReason);
}
