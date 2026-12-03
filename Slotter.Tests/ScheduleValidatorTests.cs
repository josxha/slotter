using Slotter.OpeningHours;
using static Slotter.Tests.TestData;

namespace Slotter.Tests;

public class ScheduleValidatorTests
{
    private static readonly Dictionary<int, Schedule> None = [];

    private static List<string> Errors(ScheduleInput input, IReadOnlyDictionary<int, Schedule>? existing = null) =>
        ScheduleValidator.Validate(input, existing ?? None).Errors.Select(e => e.Key).ToList();

    [Fact]
    public void ValidInput_HasNoErrors() => Assert.Empty(Errors(LabInput()));

    [Theory]
    [InlineData("10:00", "12:00", "11:30", "14:00", "OpeningHours_Error_WindowsOverlap")]
    [InlineData("12:00", "12:00", null, null, "OpeningHours_Error_EndBeforeStart")]
    [InlineData("13:00", "12:00", null, null, "OpeningHours_Error_EndBeforeStart")]
    [InlineData("12:03", "13:00", null, null, "OpeningHours_Error_TimeStep")]
    [InlineData("12", "13:00", null, null, "OpeningHours_Error_TimeFormat")]
    public void InvalidWindows_AreRejected(string s1, string e1, string? s2, string? e2, string expected)
    {
        var input = LabInput();
        var monday = input.Week.Day(DayOfWeek.Monday);
        monday.Windows = [new WindowInput { Start = s1, End = e1 }];
        if (s2 is not null)
        {
            monday.Windows.Add(new WindowInput { Start = s2, End = e2! });
        }

        Assert.Contains(expected, Errors(input));
    }

    [Fact]
    public void TouchingWindows_AreAllowed()
    {
        var input = LabInput();
        input.Week.Day(DayOfWeek.Monday).Windows =
            [new WindowInput { Start = "12:30", End = "13:15" }, new WindowInput { Start = "13:15", End = "14:00" }];

        Assert.Empty(Errors(input));
    }

    [Fact]
    public void EndOfDay_2400_IsAllowed()
    {
        var input = LabInput();
        input.Week.Day(DayOfWeek.Monday).Windows = [new WindowInput { Start = "20:00", End = "24:00" }];

        Assert.Empty(Errors(input));
    }

    [Fact]
    public void DuplicateName_CaseInsensitive_IsRejected()
    {
        var input = LabInput();
        input.Name = "lab";

        Assert.Contains("OpeningHours_Error_NameInUse", Errors(input, new Dictionary<int, Schedule> { [1] = Lab() }));
    }

    [Fact]
    public void SameName_OnEditedSchedule_IsAllowed()
    {
        var input = LabInput();
        input.Id = 1;

        Assert.Empty(Errors(input, new Dictionary<int, Schedule> { [1] = Lab() }));
    }

    [Fact]
    public void EmptyName_IsRejected()
    {
        var input = LabInput();
        input.Name = "  ";

        Assert.Contains("OpeningHours_Error_NameRequired", Errors(input));
    }

    [Fact]
    public void UnselectedDay_DiscardsItsWindows()
    {
        var input = LabInput();
        var friday = input.Week.Day(DayOfWeek.Friday);
        friday.Open = false;
        friday.Windows = [new WindowInput { Start = "bad", End = "x" }];

        Assert.Empty(Errors(input));
        var entity = input.ToEntity();
        Assert.DoesNotContain(entity.WeeklyWindows, w => w.DayOfWeek == DayOfWeek.Friday);
    }

    [Fact]
    public void OpenDayWithoutWindows_IsRejected()
    {
        var input = LabInput();
        input.Week.Day(DayOfWeek.Saturday).Open = true;

        Assert.Contains("OpeningHours_Error_OpenDayWithoutWindows", Errors(input));
    }

    [Fact]
    public void ValidityEndBeforeStart_IsRejected()
    {
        var input = LabInput();
        input.ValidFrom = new DateOnly(2027, 7, 31);
        input.ValidTo = new DateOnly(2027, 3, 15);

        Assert.Contains("OpeningHours_Error_ValidityRange", Errors(input));
    }

    [Fact]
    public void OverlappingSeasonalPeriods_AreRejected()
    {
        var input = LabInput();
        input.SeasonalPeriods =
        [
            new SeasonalPeriodInput { Name = "Summer", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30) },
            new SeasonalPeriodInput { Name = "Autumn", StartDate = new DateOnly(2027, 9, 15), EndDate = new DateOnly(2027, 10, 15) }
        ];

        var errors = ScheduleValidator.Validate(input, None).Errors;

        var error = Assert.Single(errors);
        Assert.Equal("OpeningHours_Error_PeriodsOverlap", error.Key);
        Assert.Equal(["Autumn", "Summer"], error.Args);
    }

    [Fact]
    public void OverlappingOverrides_AreRejected()
    {
        var input = LabInput();
        input.Overrides =
        [
            new DateOverrideInput { StartDate = new DateOnly(2027, 5, 6), EndDate = new DateOnly(2027, 5, 6) },
            new DateOverrideInput { StartDate = new DateOnly(2027, 5, 5), EndDate = new DateOnly(2027, 5, 7) }
        ];

        Assert.Equal(["OpeningHours_Error_OverridesOverlap"], Errors(input));
    }

    [Fact]
    public void OverrideWithWindows_ValidatesWindows()
    {
        var input = LabInput();
        input.Overrides =
        [
            new DateOverrideInput
            {
                StartDate = new DateOnly(2027, 5, 7), EndDate = new DateOnly(2027, 5, 7), Closed = false,
                Windows = [new WindowInput { Start = "14:00", End = "12:30" }]
            }
        ];

        Assert.Equal(["OpeningHours_Error_EndBeforeStart"], Errors(input));
    }

    [Fact]
    public void ParentCycle_IsRejected()
    {
        // A (1) is limited by B (2); now B is edited to be limited by A.
        var a = Lab();
        a.ParentId = 2;
        var b = Building();
        var input = ScheduleInput.From(b);
        input.ParentId = 1;

        Assert.Contains("OpeningHours_Error_ParentCycle", Errors(input, new Dictionary<int, Schedule> { [1] = a, [2] = b }));
    }

    [Fact]
    public void IndirectParentCycle_IsRejected()
    {
        var a = new Schedule { Id = 1, Name = "A", ParentId = 2 };
        var b = new Schedule { Id = 2, Name = "B", ParentId = 3 };
        var c = new Schedule { Id = 3, Name = "C" };
        var input = ScheduleInput.From(c);
        input.ParentId = 1;

        Assert.Contains("OpeningHours_Error_ParentCycle", Errors(input, new Dictionary<int, Schedule> { [1] = a, [2] = b, [3] = c }));
    }

    [Fact]
    public void WindowOutsideParent_IsSavedWithWarning()
    {
        var input = LabInput();
        input.ParentId = 2;
        input.Week.Day(DayOfWeek.Monday).Windows = [new WindowInput { Start = "18:00", End = "21:00" }];

        var result = ScheduleValidator.Validate(input, new Dictionary<int, Schedule> { [2] = Building() });

        Assert.True(result.IsValid);
        var warning = Assert.Single(result.Warnings);
        Assert.Equal("OpeningHours_Warning_OutsideParent", warning.Key);
        Assert.Equal([new TimeRange(T("20:00"), T("21:00"))], (IEnumerable<TimeRange>)warning.Args[1]);
    }

    [Fact]
    public void Name_UnicodeCaseInsensitive_IsRejected()
    {
        var existing = new Schedule { Id = 1, Name = "Ärztehaus", NormalizedName = Schedule.Normalize("Ärztehaus") };
        var input = LabInput();
        input.Name = "ärztehaus";

        Assert.Contains("OpeningHours_Error_NameInUse", Errors(input, new Dictionary<int, Schedule> { [1] = existing }));
    }

    [Fact]
    public void SeasonalPeriod_IsComparedWithParentPeriodOnItsDates()
    {
        // Parent: base Mon 07:00–20:00, period Aug–Sep Mon 10:00–12:00. Child period Aug–Sep Mon 13:00–18:00.
        var parent = Building();
        parent.SeasonalPeriods.Add(new SeasonalPeriod
        {
            Name = "Summer", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30),
            WeeklyWindows = [W(DayOfWeek.Monday, "10:00", "12:00")]
        });
        var input = LabInput();
        input.ParentId = 2;
        var period = new SeasonalPeriodInput { Name = "Lecture-free", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30) };
        period.Week.Day(DayOfWeek.Monday).Open = true;
        period.Week.Day(DayOfWeek.Monday).Windows = [new WindowInput { Start = "13:00", End = "18:00" }];
        input.SeasonalPeriods = [period];

        var result = ScheduleValidator.Validate(input, new Dictionary<int, Schedule> { [2] = parent });

        var warning = Assert.Single(result.Warnings);
        Assert.Equal("OpeningHours_Warning_OutsideParentOnDays", warning.Key);
        Assert.Equal(new Where(DayOfWeek.Monday, "Lecture-free"), warning.Args[0]);
        Assert.Equal(9, warning.Args[3]); // Mondays from 2027-08-02 to 2027-09-27
    }

    [Fact]
    public void SeasonalPeriod_WithinWiderParentPeriod_HasNoWarning()
    {
        var parent = Building();
        parent.SeasonalPeriods.Add(new SeasonalPeriod
        {
            Name = "Summer", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30),
            WeeklyWindows = [W(DayOfWeek.Saturday, "08:00", "14:00")]
        });
        var input = LabInput();
        input.ParentId = 2;
        var period = new SeasonalPeriodInput { Name = "Summer Saturdays", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30) };
        period.Week.Day(DayOfWeek.Saturday).Open = true;
        period.Week.Day(DayOfWeek.Saturday).Windows = [new WindowInput { Start = "09:00", End = "13:00" }];
        input.SeasonalPeriods = [period];

        Assert.Empty(ScheduleValidator.Validate(input, new Dictionary<int, Schedule> { [2] = parent }).Warnings);
    }

    [Fact]
    public void OverrideOutsideParent_GivesOneAggregatedWarning()
    {
        // Override 2027-07-01 to 2027-09-30, 08:00–12:00; parent is closed on weekends (26 days).
        var input = LabInput();
        input.ParentId = 2;
        input.Overrides =
        [
            new DateOverrideInput
            {
                StartDate = new DateOnly(2027, 7, 1), EndDate = new DateOnly(2027, 9, 30), Closed = false,
                Windows = [new WindowInput { Start = "08:00", End = "12:00" }]
            }
        ];

        var result = ScheduleValidator.Validate(input, new Dictionary<int, Schedule> { [2] = Building() });

        var warning = Assert.Single(result.Warnings);
        Assert.Equal(26, warning.Args[3]);
        Assert.Equal(new DateSpan(new DateOnly(2027, 7, 3), new DateOnly(2027, 9, 26)), warning.Args[4]);
    }

    [Fact]
    public void OverrideOutsideValidity_GivesWarning()
    {
        var input = LabInput();
        input.ValidTo = new DateOnly(2027, 7, 31);
        input.Overrides = [new DateOverrideInput { StartDate = new DateOnly(2027, 8, 2), EndDate = new DateOnly(2027, 8, 2) }];

        var result = ScheduleValidator.Validate(input, None);

        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, w => w.Key == "OpeningHours_Warning_OverrideOutsideValidity");
    }

    [Fact]
    public void FromAndApply_RoundTrip()
    {
        var lab = Lab();
        lab.SeasonalPeriods.Add(new SeasonalPeriod
        {
            Name = "Summer", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30),
            WeeklyWindows = [W(DayOfWeek.Monday, "10:00", "14:00")]
        });
        lab.Overrides.Add(new DateOverride { StartDate = new DateOnly(2027, 5, 6), EndDate = new DateOnly(2027, 5, 6), Reason = "Holiday" });

        var copy = ScheduleInput.From(lab).ToEntity();

        Assert.Equal(lab.WeeklyWindows.Count, copy.WeeklyWindows.Count);
        Assert.Equal("10:00–14:00", copy.SeasonalPeriods.Single().WeeklyWindows.Single().Range.ToString());
        Assert.Empty(copy.Overrides.Single().Windows);
        Assert.Equal("Holiday", copy.Overrides.Single().Reason);
    }
}
