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
        var values = new Dictionary<string, string>
        {
            ["Resource"] = problem.Resource ?? "",
            ["Count"] = problem.Count?.ToString(culture) ?? "",
            ["From"] = problem.From is { } from ? (problem.To is null ? from.ToString("ddd g", culture) : from.ToString(sameDay ? "t" : "g", culture)) : "",
            ["To"] = problem.To is { } to ? to.ToString(sameDay ? "t" : "g", culture) : "",
            ["Issue"] = problem.Issue is { } issue ? localizer[$"Booking_Violation_{issue.Violation}", issue.Subject ?? ""] : "",
        };
        var template = localizer[$"Booking_Problem_{problem.Code}"].Value;
        foreach (var (key, value) in values)
        {
            template = template.Replace("{" + key + "}", value, StringComparison.Ordinal);
        }

        return template;
    }
}
