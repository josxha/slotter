using Slotter.OpeningHours;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.OpeningHours;

public class ScheduleValidatorTests
{
    private static ScheduleValidationResult Validate(OpeningHoursSchedule s, params OpeningHoursSchedule[] others) =>
        ScheduleValidator.Validate(s, others);

    private static void AssertError(ScheduleValidationResult r, string code, string? field = null) =>
        Assert.Contains(r.Errors, e => e.Code == code && (field is null || e.Field == field));

    [Fact]
    public void Valid_schedule_has_no_errors()
    {
        var lab = Schedule("Lab").OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Thursday, "12:30", "18:30").Open(DayOfWeek.Friday, "12:30", "15:30");
        Assert.True(Validate(lab).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_name_rejected(string name)
    {
        AssertError(Validate(Schedule(name)), ScheduleIssueCodes.NameRequired, ScheduleFields.Name);
    }

    [Fact]
    public void Too_long_name_rejected()
    {
        AssertError(Validate(Schedule(new string('x', 101))), ScheduleIssueCodes.NameTooLong);
    }

    [Fact]
    public void Duplicate_name_rejected_case_insensitive_and_trimmed()
    {
        var existing = Schedule("Lab");
        AssertError(Validate(Schedule(" lab "), existing), ScheduleIssueCodes.NameDuplicate, ScheduleFields.Name);
    }

    [Fact]
    public void Renaming_to_own_name_is_allowed()
    {
        var lab = Schedule("Lab", 1);
        var others = new[] { Schedule("Building", 2) };
        Assert.True(Validate(lab, others).IsValid);
    }

    [Fact]
    public void Overlapping_windows_rejected_with_weekday()
    {
        var s = Schedule("S").Open(DayOfWeek.Tuesday, "09:00", "12:00").Open(DayOfWeek.Tuesday, "11:30", "14:00");
        var error = Assert.Single(Validate(s).Errors);
        Assert.Equal(ScheduleIssueCodes.WindowsOverlap, error.Code);
        Assert.Equal(ScheduleFields.Weekday(DayOfWeek.Tuesday), error.Field);
        Assert.Equal(["09:00–12:00", "11:30–14:00"], error.Args.Skip(1).Cast<string>());
    }

    [Fact]
    public void Touching_windows_allowed()
    {
        var s = Schedule("S").Open(DayOfWeek.Monday, "09:00", "12:00").Open(DayOfWeek.Monday, "12:00", "14:00");
        Assert.True(Validate(s).IsValid);
    }

    [Theory]
    [InlineData("14:00", "14:00")]
    [InlineData("15:00", "13:00")]
    public void Start_not_before_end_rejected(string start, string end)
    {
        AssertError(Validate(Schedule("S").Open(DayOfWeek.Monday, start, end)), ScheduleIssueCodes.WindowStartNotBeforeEnd);
    }

    [Fact]
    public void Window_beyond_day_rejected()
    {
        var s = Schedule("S");
        s.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Monday, StartMinute = 1400, EndMinute = 1500 });
        AssertError(Validate(s), ScheduleIssueCodes.WindowOutOfDay);
    }

    [Fact]
    public void Window_until_midnight_accepted()
    {
        var s = Schedule("S");
        s.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Friday, StartMinute = M("18:00"), EndMinute = 1440 });
        Assert.True(Validate(s).IsValid);
    }

    [Fact]
    public void Inverted_validity_rejected()
    {
        var s = Schedule("S");
        s.ValidFrom = D("2027-08-01");
        s.ValidUntil = D("2027-07-31");
        AssertError(Validate(s), ScheduleIssueCodes.ValidityInverted, ScheduleFields.Validity);
    }

    [Fact]
    public void Exception_reason_required()
    {
        var s = Schedule("S").Closed(" ", D("2027-05-01"));
        AssertError(Validate(s), ScheduleIssueCodes.ExceptionReasonRequired, ScheduleFields.Exception(0));
    }

    [Fact]
    public void Exception_reason_too_long_rejected()
    {
        var s = Schedule("S").Closed(new string('x', 201), D("2027-05-01"));
        AssertError(Validate(s), ScheduleIssueCodes.ExceptionReasonTooLong);
    }

    [Fact]
    public void Exception_start_after_end_rejected()
    {
        var s = Schedule("S").Closed("Break", D("2027-05-03"), D("2027-05-01"));
        AssertError(Validate(s), ScheduleIssueCodes.ExceptionStartAfterEnd);
    }

    [Fact]
    public void Open_exception_without_windows_rejected()
    {
        var s = Schedule("S").Special("Open day", D("2027-05-07"), D("2027-05-07"));
        AssertError(Validate(s), ScheduleIssueCodes.ExceptionWindowsRequired);
    }

    [Fact]
    public void Exception_windows_follow_window_rules()
    {
        var s = Schedule("S").Special("Open day", D("2027-05-07"), D("2027-05-07"), ("10:00", "14:00"), ("13:00", "18:00"));
        AssertError(Validate(s), ScheduleIssueCodes.WindowsOverlap, ScheduleFields.Exception(0));
    }

    [Fact]
    public void Overlapping_exceptions_rejected_naming_the_conflict()
    {
        var s = Schedule("S").Closed("Christmas break", D("2027-12-23"), D("2028-01-06")).Closed("Extra", D("2028-01-02"));
        var error = Assert.Single(Validate(s).Errors);
        Assert.Equal(ScheduleIssueCodes.ExceptionsOverlap, error.Code);
        Assert.Equal("Christmas break", error.Args[1]);
    }

    [Fact]
    public void Open_exceptions_on_the_same_date_with_disjoint_windows_allowed()
    {
        var s = Schedule("S")
            .Special("Team event", D("2026-12-09"), D("2026-12-09"), ("00:00", "00:03"))
            .Special("Late session", D("2026-12-09"), D("2026-12-09"), ("23:00", "24:00"));
        Assert.Empty(Validate(s).Errors);
    }

    [Fact]
    public void Touching_exceptions_on_the_same_date_allowed()
    {
        var s = Schedule("S")
            .Special("Morning", D("2026-12-09"), D("2026-12-09"), ("10:00", "12:00"))
            .Special("Afternoon", D("2026-12-09"), D("2026-12-09"), ("12:00", "14:00"));
        Assert.Empty(Validate(s).Errors);
    }

    [Fact]
    public void Open_exceptions_on_the_same_date_with_overlapping_windows_rejected()
    {
        var s = Schedule("S")
            .Special("Team event", D("2026-12-09"), D("2026-12-09"), ("10:00", "12:00"))
            .Special("Workshop", D("2026-12-09"), D("2026-12-10"), ("11:00", "13:00"));
        var error = Assert.Single(Validate(s).Errors);
        Assert.Equal(ScheduleIssueCodes.ExceptionsOverlap, error.Code);
        Assert.Equal("Team event", error.Args[1]);
    }

    [Fact]
    public void Closed_exception_and_open_exception_on_the_same_date_rejected()
    {
        var s = Schedule("S")
            .Closed("Holiday", D("2026-12-09"))
            .Special("Workshop", D("2026-12-09"), D("2026-12-09"), ("11:00", "13:00"));
        AssertError(Validate(s), ScheduleIssueCodes.ExceptionsOverlap);
    }

    [Fact]
    public void Self_as_parent_rejected()
    {
        var lab = Schedule("Lab", 1);
        lab.ParentScheduleId = 1;
        AssertError(Validate(lab), ScheduleIssueCodes.ParentSelf, ScheduleFields.Parent);
    }

    [Fact]
    public void Indirect_cycle_rejected()
    {
        var building = Schedule("Building", 1);
        var lab = Schedule("Lab", 2);
        lab.ParentScheduleId = 1;
        building.ParentScheduleId = 2;
        AssertError(Validate(building, lab), ScheduleIssueCodes.ParentCycle, ScheduleFields.Parent);
    }

    [Fact]
    public void Missing_parent_rejected()
    {
        var lab = Schedule("Lab", 2);
        lab.ParentScheduleId = 99;
        AssertError(Validate(lab), ScheduleIssueCodes.ParentNotFound);
    }

    [Fact]
    public void Windows_outside_parent_give_hint_but_save_is_valid()
    {
        var building = Schedule("Building", 1).Open(DayOfWeek.Monday, "07:00", "18:00");
        var lab = Schedule("Lab", 2).Open(DayOfWeek.Monday, "12:30", "18:30");
        lab.ParentScheduleId = 1;

        var result = Validate(lab, building);

        Assert.True(result.IsValid);
        var hint = Assert.Single(result.Hints);
        Assert.Equal(ScheduleIssueCodes.WindowOutsideParent, hint.Code);
        Assert.Equal("18:00–18:30", hint.Args[1]);
    }
}
