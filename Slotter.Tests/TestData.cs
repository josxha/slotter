using Slotter.OpeningHours;

namespace Slotter.Tests;

internal static class TestData
{
    public static int T(string hhmm) => TimeRange.TryParseTime(hhmm, out var m) ? m : throw new ArgumentException(hhmm);

    public static WeeklyWindow W(DayOfWeek day, string start, string end) =>
        new() { DayOfWeek = day, StartMinute = T(start), EndMinute = T(end) };

    public static IEnumerable<WeeklyWindow> Days(string start, string end, params DayOfWeek[] days) =>
        days.Select(d => W(d, start, end));

    public static readonly DayOfWeek[] MonThu = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday];
    public static readonly DayOfWeek[] MonFri = [.. MonThu, DayOfWeek.Friday];

    /// <summary>"Lab": Mon–Thu 12:30–18:30, Fri 12:30–15:30.</summary>
    public static Schedule Lab(int id = 1) => new()
    {
        Id = id,
        Name = "Lab",
        NormalizedName = "LAB",
        WeeklyWindows = [.. Days("12:30", "18:30", MonThu), W(DayOfWeek.Friday, "12:30", "15:30")]
    };

    /// <summary>"University building": Mon–Fri 07:00–20:00.</summary>
    public static Schedule Building(int id = 2) => new()
    {
        Id = id,
        Name = "University building",
        NormalizedName = "UNIVERSITY BUILDING",
        WeeklyWindows = [.. Days("07:00", "20:00", MonFri)]
    };

    public static string Show(DayHours day) =>
        day.IsClosed ? "closed" : string.Join(", ", day.Windows);

    public static ScheduleInput LabInput()
    {
        var input = new ScheduleInput { Name = "Lab" };
        foreach (var day in input.Week.Days.Where(d => MonFri.Contains(d.Day)))
        {
            day.Open = true;
            day.Windows = [new WindowInput { Start = "12:30", End = day.Day == DayOfWeek.Friday ? "15:30" : "18:30" }];
        }

        return input;
    }

    public static DayInput Day(this WeekInput week, DayOfWeek day) => week.Days.Single(d => d.Day == day);
}
