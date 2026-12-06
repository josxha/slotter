using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Resources;

namespace Slotter.Bookings;

/// <summary>Text for the reminder lead time, e.g. "1 day" or "2 hours 30 minutes".</summary>
public static class ReminderLead
{
    public static string Text(int minutes, IStringLocalizer<AppStrings> localizer)
    {
        var days = minutes / 1440;
        var hours = minutes % 1440 / 60;
        var rest = minutes % 60;
        var parts = new List<string>();
        Add(parts, days, "Day", localizer);
        Add(parts, hours, "Hour", localizer);
        Add(parts, rest, "Minute", localizer);
        return string.Join(" ", parts);
    }

    private static void Add(List<string> parts, int value, string unit, IStringLocalizer<AppStrings> localizer)
    {
        if (value > 0)
        {
            parts.Add(value == 1 ? localizer[$"Reminder_Lead_{unit}"] : localizer[$"Reminder_Lead_{unit}s", value.ToString(CultureInfo.CurrentCulture)]);
        }
    }
}
