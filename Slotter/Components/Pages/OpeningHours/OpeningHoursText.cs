using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.OpeningHours;
using Slotter.Resources;

namespace Slotter.Components.Pages.OpeningHours;

/// <summary>Formatting helpers shared by the opening hours pages.</summary>
public static class OpeningHoursText
{
    /// <summary>Monday first, as used in the form and preview.</summary>
    public static readonly DayOfWeek[] Week =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    public static string DayName(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(day);

    public static string ShortDayName(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(day);

    public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

    public static string Windows(IEnumerable<TimeWindow> windows, IStringLocalizer<AppStrings> l)
    {
        var list = windows.ToList();
        return list.Count == 0 ? l["OH_Closed"] : string.Join(", ", list);
    }

    /// <summary>Localized message of a validation error or hint. Weekday arguments become day names.</summary>
    public static string Issue(ScheduleIssue issue, IStringLocalizer<AppStrings> l)
    {
        var args = issue.Args.Select(a => a is DayOfWeek d ? DayName(d) : a).ToArray();
        return l[$"OH_Err_{issue.Code}", args];
    }

    public static string Validity(OpeningHoursSchedule s, IStringLocalizer<AppStrings> l) => (s.ValidFrom, s.ValidUntil) switch
    {
        (null, null) => l["OH_Validity_Always"],
        ({ } from, null) => l["OH_Validity_From", Date(from)],
        (null, { } until) => l["OH_Validity_Until", Date(until)],
        ({ } from, { } until) => l["OH_Validity_Range", Date(from), Date(until)],
    };

    /// <summary>Compact weekly hours, grouping consecutive days with equal windows, e.g. "Mon–Thu 12:30–18:30".</summary>
    public static string WeeklySummary(OpeningHoursSchedule s, IStringLocalizer<AppStrings> l)
    {
        var parts = new List<string>();
        var i = 0;
        while (i < Week.Length)
        {
            var windows = Windows(TimeWindow.Normalize(s.WindowsOf(Week[i])), l);
            var j = i;
            while (j + 1 < Week.Length && Windows(TimeWindow.Normalize(s.WindowsOf(Week[j + 1])), l) == windows)
            {
                j++;
            }

            if (windows != l["OH_Closed"])
            {
                var days = i == j ? ShortDayName(Week[i]) : $"{ShortDayName(Week[i])}–{ShortDayName(Week[j])}";
                parts.Add($"{days} {windows}");
            }

            i = j + 1;
        }

        return parts.Count == 0 ? l["OH_Closed"] : string.Join("; ", parts);
    }

    public static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public static int ToMinute(TimeSpan time) => (int)time.TotalMinutes;

    /// <summary>End time 00:00 means end of day (minute 1440) if the window starts after 00:00; 00:00–00:00 stays empty and fails validation.</summary>
    public static int ToEndMinute(TimeSpan end, TimeSpan start) =>
        end == TimeSpan.Zero && start > TimeSpan.Zero ? TimeWindow.MinutesPerDay : (int)end.TotalMinutes;

    public static TimeSpan FromMinute(int minute) => minute >= TimeWindow.MinutesPerDay ? TimeSpan.Zero : TimeSpan.FromMinutes(minute);
}
