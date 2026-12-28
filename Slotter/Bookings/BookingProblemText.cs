using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Slotter.Bookings;

/// <summary>Localized text of a <see cref="BookingProblem"/>: resx <c>Booking_Problem_{Code}</c> with named placeholders.</summary>
public static class BookingProblemText
{
    public static string Format(IStringLocalizer localizer, BookingProblem problem)
    {
        var culture = CultureInfo.CurrentCulture;
        var sameDay = problem is { From: { } f, To: { } t } && f.Date == t.Date;
        var blocked = problem.Code is BookingProblemCode.Blocked or BookingProblemCode.BlockedOpenEnd or BookingProblemCode.UsedByEvent;
        var values = new Dictionary<string, string>
        {
            ["Resource"] = problem.Resource ?? "",
            ["Count"] = problem.Count?.ToString(culture) ?? "",
            ["Duration"] = problem.Count is { } minutes ? Duration(localizer, minutes) : "",
            ["From"] = problem.From is { } from
                ? blocked || problem.To is null ? BookingFormat.DayTime(from) : from.ToString(sameDay ? "t" : "g", culture)
                : "",
            ["To"] = problem.To is { } to ? sameDay ? to.ToString("t", culture) : blocked ? BookingFormat.DayTime(to) : to.ToString("g", culture) : "",
            ["Until"] = problem.Until is { } until ? until.ToString(problem.To is { } end && end.Date == until.Date ? "t" : "g", culture) : "",
            ["BufferFrom"] = problem.BufferFrom is { } bufferFrom
                ? bufferFrom.ToString(problem.From is { } first && first.Date == bufferFrom.Date ? "t" : "g", culture)
                : "",
            ["Reason"] = problem.Reason ?? "",
            ["Amount"] = problem.Amount?.ToString("N2", culture) ?? "",
            ["Issue"] = problem.Issue is { } issue ? localizer[$"Booking_Violation_{issue.Violation}", issue.Subject ?? ""] : "",
        };
        var name = problem is { Code: BookingProblemCode.BufferConflict, BufferFrom: not null } ? "BufferConflictBefore" : problem.Code.ToString();
        var template = localizer[$"Booking_Problem_{name}"].Value;
        foreach (var (key, value) in values)
        {
            template = template.Replace("{" + key + "}", value, StringComparison.Ordinal);
        }

        return template;
    }

    /// <summary><paramref name="minutes"/> in the largest dividing unit, e.g. "7 days".</summary>
    private static string Duration(IStringLocalizer localizer, int minutes)
    {
        var (value, unit) = Time.TimeUnits.Split(minutes);
        return localizer[$"Duration_{unit}_{(value == 1 ? "One" : "Other")}", value];
    }
}
