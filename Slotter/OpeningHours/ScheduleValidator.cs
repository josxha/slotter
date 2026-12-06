namespace Slotter.OpeningHours;

/// <summary>Validation error or hint. <see cref="Code"/> maps to a localized message; <see cref="Field"/> names the affected input.</summary>
public sealed record ScheduleIssue(string Code, string Field, params object[] Args);

public static class ScheduleIssueCodes
{
    public const string NameRequired = "NameRequired";
    public const string NameTooLong = "NameTooLong";
    public const string NameDuplicate = "NameDuplicate";
    public const string ValidityInverted = "ValidityInverted";
    public const string WindowStartNotBeforeEnd = "WindowStartNotBeforeEnd";
    public const string WindowOutOfDay = "WindowOutOfDay";
    public const string WindowsOverlap = "WindowsOverlap";
    public const string ParentSelf = "ParentSelf";
    public const string ParentCycle = "ParentCycle";
    public const string ParentNotFound = "ParentNotFound";
    public const string ExceptionReasonRequired = "ExceptionReasonRequired";
    public const string ExceptionReasonTooLong = "ExceptionReasonTooLong";
    public const string ExceptionStartAfterEnd = "ExceptionStartAfterEnd";
    public const string ExceptionWindowsRequired = "ExceptionWindowsRequired";
    public const string ExceptionsOverlap = "ExceptionsOverlap";

    /// <summary>A time window lacks start or end. Raised by the form before domain validation.</summary>
    public const string TimeMissing = "TimeMissing";

    /// <summary>Hint, not an error.</summary>
    public const string WindowOutsideParent = "WindowOutsideParent";
}

public static class ScheduleFields
{
    public const string Name = "Name";
    public const string Validity = "Validity";
    public const string Parent = "Parent";

    public static string Weekday(DayOfWeek day) => $"Weekday:{day}";

    public const string ExceptionPrefix = "Exception:";

    public static string Exception(int index) => $"{ExceptionPrefix}{index}";
}

public sealed class ScheduleValidationResult
{
    public List<ScheduleIssue> Errors { get; } = [];

    public List<ScheduleIssue> Hints { get; } = [];

    public bool IsValid => Errors.Count == 0;
}

public static class ScheduleValidator
{
    /// <summary>
    /// Validates <paramref name="schedule"/> against its own rules and the other saved schedules
    /// (uniqueness, parent existence, cycles, hints for windows outside the parent's weekly hours).
    /// </summary>
    /// <param name="others">All saved schedules except <paramref name="schedule"/> itself.</param>
    public static ScheduleValidationResult Validate(OpeningHoursSchedule schedule, IReadOnlyCollection<OpeningHoursSchedule> others)
    {
        var result = new ScheduleValidationResult();

        ValidateName(schedule, others, result);

        if (schedule.ValidFrom is { } from && schedule.ValidUntil is { } until && from > until)
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ValidityInverted, ScheduleFields.Validity));
        }

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            ValidateWindows(schedule.WindowsOf(day).ToList(), ScheduleFields.Weekday(day), result, day);
        }

        ValidateExceptions(schedule, result);
        ValidateParent(schedule, others, result);

        return result;
    }

    private static void ValidateName(OpeningHoursSchedule schedule, IReadOnlyCollection<OpeningHoursSchedule> others, ScheduleValidationResult result)
    {
        var name = schedule.Name.Trim();
        if (name.Length == 0)
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.NameRequired, ScheduleFields.Name));
            return;
        }

        if (name.Length > OpeningHoursSchedule.NameMaxLength)
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.NameTooLong, ScheduleFields.Name, OpeningHoursSchedule.NameMaxLength));
        }

        var normalized = OpeningHoursSchedule.Normalize(name);
        if (others.Any(o => o.Id != schedule.Id && o.NormalizedName == normalized))
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.NameDuplicate, ScheduleFields.Name, name));
        }
    }

    private static void ValidateWindows(List<TimeWindow> windows, string field, ScheduleValidationResult result, object label)
    {
        foreach (var w in windows)
        {
            if (w.StartMinute < 0 || w.EndMinute > TimeWindow.MinutesPerDay)
            {
                result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.WindowOutOfDay, field, label, w.ToString()));
            }
            else if (w.StartMinute >= w.EndMinute)
            {
                result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.WindowStartNotBeforeEnd, field, label, w.ToString()));
            }
        }

        var valid = windows.Where(w => w.IsValid).OrderBy(w => w.StartMinute).ToList();
        for (var i = 0; i < valid.Count; i++)
        {
            for (var j = i + 1; j < valid.Count; j++)
            {
                if (valid[i].Overlaps(valid[j]))
                {
                    result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.WindowsOverlap, field, label, valid[i].ToString(), valid[j].ToString()));
                }
            }
        }
    }

    private static void ValidateExceptions(OpeningHoursSchedule schedule, ScheduleValidationResult result)
    {
        for (var i = 0; i < schedule.Exceptions.Count; i++)
        {
            var ex = schedule.Exceptions[i];
            var field = ScheduleFields.Exception(i);
            var reason = ex.Reason.Trim();

            if (reason.Length == 0)
            {
                result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ExceptionReasonRequired, field));
            }
            else if (reason.Length > OpeningHoursException.ReasonMaxLength)
            {
                result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ExceptionReasonTooLong, field, OpeningHoursException.ReasonMaxLength));
            }

            if (ex.StartDate > ex.EndDate)
            {
                result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ExceptionStartAfterEnd, field, reason));
            }

            if (!ex.IsClosed)
            {
                if (ex.Windows.Count == 0)
                {
                    result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ExceptionWindowsRequired, field, reason));
                }

                ValidateWindows(ex.Windows.Select(w => w.Window).ToList(), field, result, reason);
            }

            for (var j = 0; j < i; j++)
            {
                var other = schedule.Exceptions[j];
                if (ex.StartDate <= ex.EndDate && other.StartDate <= other.EndDate && ex.ConflictsWith(other))
                {
                    result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ExceptionsOverlap, field, reason, other.Reason.Trim()));
                }
            }
        }
    }

    private static void ValidateParent(OpeningHoursSchedule schedule, IReadOnlyCollection<OpeningHoursSchedule> others, ScheduleValidationResult result)
    {
        if (schedule.ParentScheduleId is not { } parentId)
        {
            return;
        }

        if (schedule.Id != 0 && parentId == schedule.Id)
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ParentSelf, ScheduleFields.Parent));
            return;
        }

        var parent = others.FirstOrDefault(o => o.Id == parentId && o.Id != schedule.Id);
        if (parent is null)
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ParentNotFound, ScheduleFields.Parent));
            return;
        }

        if (schedule.Id != 0 && ScheduleGraph.Descendants(others, schedule.Id).Contains(parentId))
        {
            result.Errors.Add(new ScheduleIssue(ScheduleIssueCodes.ParentCycle, ScheduleFields.Parent, parent.Name));
            return;
        }

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var outside = TimeWindow.Except(schedule.WindowsOf(day).Where(w => w.IsValid), parent.WindowsOf(day));
            foreach (var w in outside)
            {
                result.Hints.Add(new ScheduleIssue(ScheduleIssueCodes.WindowOutsideParent, ScheduleFields.Weekday(day), day, w.ToString(), parent.Name));
            }
        }
    }
}
