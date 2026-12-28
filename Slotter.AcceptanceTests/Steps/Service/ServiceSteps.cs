using Slotter.Bookables;
using System.Text.RegularExpressions;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookings;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Resources;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Helpers for steps of capabilities that state rules rather than pages: they act and check through the app's services.
/// Texts are the English texts the app shows for a result.
/// </summary>
public sealed class ServiceSteps(SlotterDriver driver)
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    /// <summary>The English text of <paramref name="problem"/>, as the booking pages show it.</summary>
    public string Text(BookingProblem problem) => InEnglish(() => BookingProblemText.Format(Localizer, problem));

    /// <summary>
    /// Whether <paramref name="problem"/> is the problem a spec names with <paramref name="message"/>. Specs state the intent of a
    /// message, not its wording, so known messages are matched by code and data; others by the English text.
    /// </summary>
    public bool Matches(BookingProblem problem, string message)
    {
        var resourceRule = Regex.Match(message, @"^(.+): (no permission for this resource|outside opening hours)$");
        if (resourceRule.Success)
        {
            var violation = resourceRule.Groups[2].Value.StartsWith("no", StringComparison.Ordinal)
                ? BookingViolation.NoAccess
                : BookingViolation.OutsideOpeningHours;
            return problem is { Code: BookingProblemCode.ResourceRule } && problem.Resource == resourceRule.Groups[1].Value
                && problem.Issue?.Violation == violation;
        }

        var buffer = Regex.Match(message, @"^(.+) is already booked (\d\d:\d\d)–(\d\d:\d\d) \(with buffer (until|from) (\d\d:\d\d)\)$");
        if (buffer.Success)
        {
            var edge = At(buffer.Groups[5].Value);
            return problem is { Code: BookingProblemCode.BufferConflict } && problem.Resource == buffer.Groups[1].Value
                && problem.From == At(buffer.Groups[2].Value) && problem.To == At(buffer.Groups[3].Value)
                && (buffer.Groups[4].Value == "until" ? problem.Until == edge : problem.BufferFrom == edge);
        }

        var conflict = Regex.Match(message, @"^(.+) is already booked (\d\d:\d\d)–(\d\d:\d\d)$");
        if (conflict.Success)
        {
            return problem is { Code: BookingProblemCode.Conflict } && problem.Resource == conflict.Groups[1].Value
                && problem.From == At(conflict.Groups[2].Value) && problem.To == At(conflict.Groups[3].Value);
        }

        // "X is blocked Monday 08:00–17:00: reason" or, over several days, "X is blocked Monday 08:00–Friday 18:00: reason".
        var blocked = Regex.Match(message, @"^(.+) is blocked (\w+) (\d\d:\d\d)–(?:(\w+) )?(\d\d:\d\d): (.+)$");
        if (blocked.Success)
        {
            var day = Offset(blocked.Groups[2].Value);
            var endDay = blocked.Groups[4].Success ? Offset(blocked.Groups[4].Value) : day;
            return problem is { Code: BookingProblemCode.Blocked } && problem.Resource == blocked.Groups[1].Value
                && problem.From == At(blocked.Groups[3].Value, day) && problem.To == At(blocked.Groups[5].Value, endDay)
                && problem.Reason == blocked.Groups[6].Value;
        }

        var deadline = Regex.Match(message, @"^cancellation was possible until (\w+) (\d\d:\d\d)$");
        if (deadline.Success)
        {
            return problem is { Code: BookingProblemCode.CancellationDeadlinePassed }
                && problem.From == At(deadline.Groups[2].Value, Offset(deadline.Groups[1].Value));
        }

        // "can be booked at most 7 days ahead, latest start Monday 09:00 next week"
        var horizon = Regex.Match(message, @"^can be booked at most (\d+) days ahead, latest start (\w+) (\d\d:\d\d)( next week)?$");
        if (horizon.Success)
        {
            var offset = Offset(horizon.Groups[2].Value) + (horizon.Groups[4].Success ? 7 : 0);
            return problem is { Code: BookingProblemCode.BeyondHorizon } && problem.Count == int.Parse(horizon.Groups[1].Value) * 1440
                && problem.From == At(horizon.Groups[3].Value, offset);
        }

        var code = message switch
        {
            "start is in the past" => BookingProblemCode.StartInPast,
            "this booking cannot be cancelled by you" => BookingProblemCode.SelfCancellationDisabled,
            "own bookings cannot be changed; cancel and book again" => BookingProblemCode.OwnBookingCannotBeChanged,
            "changed in the meantime" => BookingProblemCode.ChangedMeanwhile,
            "this booking belongs to an event" => BookingProblemCode.BelongsToEvent,
            _ => (BookingProblemCode?)null,
        };
        return code is not null
            ? problem.Code == code
            : Text(problem).Contains(message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Like <see cref="Matches(BookingProblem, string)"/> for a problem of an event save.</summary>
    public bool Matches(EventProblem problem, string message)
    {
        if (problem.Detail is { } detail)
        {
            return Matches(problem.Resource is not null && detail.Resource is null ? detail with { Resource = problem.Resource } : detail, message);
        }

        var code = message switch
        {
            "ended events cannot be changed" => EventProblemCode.Ended,
            "changed in the meantime" => EventProblemCode.ChangedMeanwhile,
            "cancel the event first" => EventProblemCode.CancelFirst,
            _ => (EventProblemCode?)null,
        };
        return code is not null ? problem.Code == code : Text(problem).Contains(message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Asserts that <paramref name="problems"/> has one that <see cref="Matches(BookingProblem, string)"/> the message.</summary>
    public void AssertReported(IReadOnlyList<BookingProblem> problems, string message) =>
        Assert.True(problems.Any(p => Matches(p, message)), $"\"{message}\" not among: {string.Join(" / ", Texts(problems))} ({string.Join(", ", problems)})");

    /// <summary>Asserts that <paramref name="problems"/> has one that <see cref="Matches(EventProblem, string)"/> the message.</summary>
    public void AssertReported(IReadOnlyList<EventProblem> problems, string message) =>
        Assert.True(problems.Any(p => Matches(p, message)), $"\"{message}\" not among: {string.Join(" / ", Texts(problems))} ({string.Join(", ", problems)})");

    /// <summary>The English text of <paramref name="problem"/>, as the event pages show it.</summary>
    public string Text(EventProblem problem) => InEnglish(() => EventProblemText.Format(Localizer, problem));

    /// <summary>The English texts of <paramref name="problems"/>.</summary>
    public List<string> Texts(IEnumerable<EventProblem> problems) => problems.Select(Text).ToList();

    /// <summary>The English texts of <paramref name="problems"/>.</summary>
    public List<string> Texts(IEnumerable<BookingProblem> problems) => problems.Select(Text).ToList();

    private IStringLocalizer Localizer => driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>();

    /// <summary>Runs <paramref name="format"/> with English as UI culture.</summary>
    public static string InEnglish(Func<string> format)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = English;
        try
        {
            return format();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    /// <summary>The event log entries in English as "text | actor | subject", newest first, as the administrator sees them.</summary>
    public async Task<List<string>> EventLogAsync()
    {
        // Queued account emails record a failure only when their send has finished.
        await driver.Server.QueuedEmailsSentAsync();
        var admin = await driver.AdministratorAsync();
        var page = await driver.WithAsync<EventLogQueryService, EventPage>(s => s.SearchAsync(admin, new EventFilter(MinimumLevel: EventLevel.Information), 0, 500));
        return page.Items.Select(e => InEnglish(() => $"{EventText.Format(Localizer, e)} | {EventText.Actor(Localizer, e)} | {EventText.Subject(Localizer, e)}")).ToList();
    }

    /// <summary>The rule violation a spec names, e.g. "outside opening hours" or "option required: Material".</summary>
    public static BookingIssue Issue(string text)
    {
        var subject = Regex.Match(text, @"^(?:option required: (?<s>.+)|more than one value of (?<s>.+)|no permission for value (?<s>.+))$");
        var name = subject.Success ? text[..text.IndexOf(subject.Groups["s"].Value, StringComparison.Ordinal)] : text;
        var violation = name.TrimEnd(' ', ':') switch
        {
            "user not found" => BookingViolation.UserNotFound,
            "not allowed to book for others" => BookingViolation.NotAllowedForOthers,
            "no permission for this resource" => BookingViolation.NoAccess,
            "self-booking not allowed" => BookingViolation.SelfBookingNotAllowed,
            "not on a slot boundary" => BookingViolation.NotOnSlotBoundary,
            "duration not a multiple of the slot length" => BookingViolation.DurationNotMultipleOfStep,
            "shorter than the minimum duration" => BookingViolation.ShorterThanMinimum,
            "outside opening hours" => BookingViolation.OutsideOpeningHours,
            "option required" => BookingViolation.OptionRequired,
            "more than one value of" => BookingViolation.OptionValueTwice,
            "no permission for value" => BookingViolation.OptionValueNoPermission,
            _ => throw new ArgumentException($"Unknown violation \"{text}\"."),
        };
        return new BookingIssue(violation, subject.Success ? subject.Groups["s"].Value : null);
    }

    /// <summary>The event log entries, newest first, with their details.</summary>
    public async Task<IReadOnlyList<EventLogEntry>> EventEntriesAsync()
    {
        // Queued account emails record a failure only when their send has finished.
        await driver.Server.QueuedEmailsSentAsync();
        var admin = await driver.AdministratorAsync();
        var page = await driver.WithAsync<EventLogQueryService, EventPage>(s => s.SearchAsync(admin, new EventFilter(MinimumLevel: EventLevel.Information), 0, 500));
        return page.Items;
    }

    /// <summary>Monday, the app's today, at <paramref name="time"/> plus <paramref name="days"/>.</summary>
    public DateTime At(string time, int days = 0) => driver.Day(days, 0) + TimeSpan.Parse(time, CultureInfo.InvariantCulture);

    /// <summary>The day offset of a weekday the specs name, counted from Monday (today).</summary>
    public static int Offset(string day) => ((int)Enum.Parse<DayOfWeek>(day, ignoreCase: true) - (int)DayOfWeek.Monday + 7) % 7;
}
