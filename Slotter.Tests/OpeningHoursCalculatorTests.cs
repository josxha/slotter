using Slotter.OpeningHours;
using static Slotter.Tests.TestData;

namespace Slotter.Tests;

public class OpeningHoursCalculatorTests
{
    private static OpeningHoursCalculator Calc(params Schedule[] schedules) =>
        new(schedules.ToDictionary(s => s.Id));

    private static DateOnly D(string iso) => DateOnly.Parse(iso);

    // Story 1
    [Fact]
    public void BaseHours_ShowWindowsPerWeekday_WeekendClosed()
    {
        var week = Calc(Lab()).GetRange(1, D("2027-05-03"), 7); // Monday

        Assert.Equal(["12:30–18:30", "12:30–18:30", "12:30–18:30", "12:30–18:30", "12:30–15:30", "closed", "closed"],
            week.Select(Show));
        Assert.All(week, d => Assert.Equal(HoursSource.BaseHours, d.Source));
    }

    [Fact]
    public void BaseHours_TwoWindowsPerDay_GapIsClosed()
    {
        var s = new Schedule { Id = 1, WeeklyWindows = [W(DayOfWeek.Monday, "12:30", "13:15"), W(DayOfWeek.Monday, "13:45", "18:30")] };

        Assert.Equal("12:30–13:15, 13:45–18:30", Show(Calc(s).GetDay(1, D("2027-05-03"))));
    }

    [Fact]
    public void BaseHours_TouchingWindowsAreMerged()
    {
        var s = new Schedule { Id = 1, WeeklyWindows = [W(DayOfWeek.Monday, "12:30", "13:15"), W(DayOfWeek.Monday, "13:15", "14:00")] };

        Assert.Equal("12:30–14:00", Show(Calc(s).GetDay(1, D("2027-05-03"))));
    }

    // Story 2
    [Theory]
    [InlineData("2027-03-14", "closed")]
    [InlineData("2027-03-15", "12:30–18:30")]
    [InlineData("2027-07-30", "12:30–15:30")]
    [InlineData("2027-08-01", "closed")]
    public void Validity_ClosedOutsideInclusiveRange(string date, string expected)
    {
        var lab = Lab();
        lab.ValidFrom = D("2027-03-15");
        lab.ValidTo = D("2027-07-31");

        var day = Calc(lab).GetDay(1, D(date));

        Assert.Equal(expected, Show(day));
    }

    [Fact]
    public void Validity_OutsideRange_SourceIsOutsideValidity()
    {
        var lab = Lab();
        lab.ValidTo = D("2027-07-31");

        Assert.Equal(HoursSource.OutsideValidity, Calc(lab).GetDay(1, D("2027-08-02")).Source);
    }

    [Fact]
    public void SeasonalPeriod_ReplacesBaseHoursOnItsDates()
    {
        var lab = WithLectureFreePeriod(Lab());
        var calc = Calc(lab);

        var inside = calc.GetDay(1, D("2027-08-02"));
        Assert.Equal("10:00–14:00", Show(inside));
        Assert.Equal(HoursSource.SeasonalPeriod, inside.Source);
        Assert.Equal("Lecture-free period", inside.Reason);
        Assert.Equal("12:30–18:30", Show(calc.GetDay(1, D("2027-10-04"))));
        Assert.Equal("12:30–18:30", Show(calc.GetDay(1, D("2027-07-26"))));
    }

    [Fact]
    public void Override_TakesPrecedenceOverSeasonalPeriod()
    {
        var lab = WithLectureFreePeriod(Lab());
        lab.Overrides.Add(new DateOverride { StartDate = D("2027-08-03"), EndDate = D("2027-08-03"), Reason = "Inventory" });

        var day = Calc(lab).GetDay(1, D("2027-08-03"));

        Assert.True(day.IsClosed);
        Assert.Equal(HoursSource.Override, day.Source);
    }

    // Story 3
    [Fact]
    public void Override_ClosedDayWithReason_NeighboursUnchanged()
    {
        var lab = Lab();
        lab.Overrides.Add(new DateOverride { StartDate = D("2027-05-06"), EndDate = D("2027-05-06"), Reason = "Ascension Day" });
        var calc = Calc(lab);

        var day = calc.GetDay(1, D("2027-05-06"));

        Assert.True(day.IsClosed);
        Assert.Equal("Ascension Day", day.Reason);
        Assert.Equal("12:30–18:30", Show(calc.GetDay(1, D("2027-05-05"))));
        Assert.Equal("12:30–15:30", Show(calc.GetDay(1, D("2027-05-07"))));
    }

    [Fact]
    public void Override_ReplacementWindowsExactly()
    {
        var lab = Lab();
        lab.Overrides.Add(new DateOverride
        {
            StartDate = D("2027-05-07"), EndDate = D("2027-05-07"),
            Windows = [new DayWindow { StartMinute = T("12:30"), EndMinute = T("14:00") }]
        });

        Assert.Equal("12:30–14:00", Show(Calc(lab).GetDay(1, D("2027-05-07"))));
    }

    [Fact]
    public void Override_RangeClosesEveryDay()
    {
        var lab = Lab();
        lab.Overrides.Add(new DateOverride { StartDate = D("2027-12-23"), EndDate = D("2028-01-06") });

        var days = Calc(lab).GetRange(1, D("2027-12-23"), 15);

        Assert.All(days, d => Assert.True(d.IsClosed));
        Assert.False(Calc(lab).GetDay(1, D("2028-01-07")).IsClosed);
    }

    [Fact]
    public void Override_OpensClosedWeekday()
    {
        var lab = Lab();
        lab.Overrides.Add(new DateOverride
        {
            StartDate = D("2027-05-08"), EndDate = D("2027-05-08"), // Saturday
            Windows = [new DayWindow { StartMinute = T("10:00"), EndMinute = T("14:00") }]
        });

        Assert.Equal("10:00–14:00", Show(Calc(lab).GetDay(1, D("2027-05-08"))));
    }

    // Story 4
    [Fact]
    public void Parent_ClosureAppliesToChild_WithParentReason()
    {
        var building = Building();
        building.Overrides.Add(new DateOverride { StartDate = D("2027-05-06"), EndDate = D("2027-05-06"), Reason = "Ascension Day" });
        var lab = Lab();
        lab.ParentId = building.Id;

        var day = Calc(lab, building).GetDay(1, D("2027-05-06"));

        Assert.True(day.IsClosed);
        Assert.Equal(HoursSource.Parent, day.Source);
        Assert.Equal("University building", day.LimitedBy);
        Assert.Equal("Ascension Day", day.Reason);
    }

    [Fact]
    public void Parent_IntersectionCutsChildWindows()
    {
        var lab = new Schedule { Id = 1, Name = "Lab", ParentId = 2, WeeklyWindows = [W(DayOfWeek.Monday, "18:00", "21:00")] };

        var day = Calc(lab, Building()).GetDay(1, D("2027-05-03"));

        Assert.Equal("18:00–20:00", Show(day));
        Assert.Equal("University building", day.LimitedBy);
    }

    [Fact]
    public void Parent_ChangeAfterwardsShortensChild()
    {
        var lab = Lab();
        lab.ParentId = 2;
        var building = new Schedule { Id = 2, Name = "University building", WeeklyWindows = [W(DayOfWeek.Monday, "07:00", "17:00")] };

        Assert.Equal("12:30–17:00", Show(Calc(lab, building).GetDay(1, D("2027-05-03"))));
    }

    [Fact]
    public void Parent_IsRecursive()
    {
        var campus = new Schedule { Id = 3, Name = "Campus" };
        campus.Overrides.Add(new DateOverride { StartDate = D("2027-05-04"), EndDate = D("2027-05-04"), Reason = "Power cut" });
        var building = Building();
        building.ParentId = 3;
        building.WeeklyWindows.Clear();
        building.WeeklyWindows.AddRange(Days("00:00", "24:00", MonFri));
        campus.WeeklyWindows.AddRange(Days("00:00", "24:00", MonFri));
        var lab = Lab();
        lab.ParentId = 2;

        Assert.True(Calc(lab, building, campus).GetDay(1, D("2027-05-04")).IsClosed);
        Assert.False(Calc(lab, building, campus).GetDay(1, D("2027-05-05")).IsClosed);
    }

    [Fact]
    public void Parent_WithinParentHours_WindowsUnchanged()
    {
        var lab = Lab();
        lab.ParentId = 2;

        var week = Calc(lab, Building()).GetRange(1, D("2027-05-03"), 7);

        Assert.Equal("12:30–18:30", Show(week[0]));
        Assert.All(week, d => Assert.Null(d.LimitedBy));
    }

    // FR-021: wall-clock windows across daylight saving changes (Europe/Berlin).
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Theory]
    [InlineData("2027-03-28T00:59:00Z", "02:00", "03:00", false)] // 01:59 CET, before the window
    [InlineData("2027-03-28T01:00:00Z", "02:00", "03:00", false)] // 03:00 CEST: 02:00–03:00 does not exist
    [InlineData("2027-03-28T01:00:00Z", "03:00", "04:00", true)]  // 03:00 CEST
    [InlineData("2027-10-31T00:30:00Z", "02:00", "03:00", true)]  // first 02:30 (CEST)
    [InlineData("2027-10-31T01:30:00Z", "02:00", "03:00", true)]  // second 02:30 (CET)
    [InlineData("2027-10-31T02:00:00Z", "02:00", "03:00", false)] // 03:00 CET
    public void IsOpen_UsesWallClockTimeInSystemTimeZone(string instant, string start, string end, bool expected)
    {
        var s = new Schedule { Id = 1, WeeklyWindows = [W(DayOfWeek.Sunday, start, end)] };

        Assert.Equal(expected, Calc(s).IsOpen(1, DateTimeOffset.Parse(instant), Berlin));
    }

    [Fact]
    public void IsOpen_EndIsExclusive_AndParentApplies()
    {
        var lab = Lab();
        lab.ParentId = 2;
        var building = new Schedule { Id = 2, Name = "B", WeeklyWindows = [W(DayOfWeek.Monday, "07:00", "17:00")] };
        var calc = Calc(lab, building);

        Assert.True(calc.IsOpen(1, new DateTimeOffset(2027, 5, 3, 16, 59, 0, TimeSpan.FromHours(2)), Berlin));
        Assert.False(calc.IsOpen(1, new DateTimeOffset(2027, 5, 3, 17, 0, 0, TimeSpan.FromHours(2)), Berlin));
        Assert.False(calc.IsOpen(1, new DateTimeOffset(2027, 5, 3, 12, 29, 0, TimeSpan.FromHours(2)), Berlin));
    }

    private static Schedule WithLectureFreePeriod(Schedule s)
    {
        s.SeasonalPeriods.Add(new SeasonalPeriod
        {
            Name = "Lecture-free period",
            StartDate = D("2027-08-01"),
            EndDate = D("2027-09-30"),
            WeeklyWindows = [.. Days("10:00", "14:00", MonFri)]
        });
        return s;
    }
}
