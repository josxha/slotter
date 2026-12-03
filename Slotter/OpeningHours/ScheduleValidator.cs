using System.Globalization;

namespace Slotter.OpeningHours;

/// <summary>Localizable message: resource key plus format arguments.</summary>
public sealed record Message(string Key, params object[] Args);

public sealed class ValidationResult
{
    public List<Message> Errors { get; } = [];
    public List<Message> Warnings { get; } = [];
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Validates a <see cref="ScheduleInput"/> against FR-002 to FR-013 and converts it to an entity.</summary>
public static class ScheduleValidator
{
    /// <summary>Maximum override length checked against the parent's hours (warnings only).</summary>
    private const int MaxWarningDays = 366;

    /// <param name="existing">All stored schedules by id, including the edited one (with its stored state).</param>
    public static ValidationResult Validate(ScheduleInput input, IReadOnlyDictionary<int, Schedule> existing)
    {
        var result = new ValidationResult();
        var name = input.Name.Trim();

        if (name.Length == 0)
        {
            result.Errors.Add(new Message("OpeningHours_Error_NameRequired"));
        }
        else if (name.Length > Schedule.NameMaxLength)
        {
            result.Errors.Add(new Message("OpeningHours_Error_NameTooLong", Schedule.NameMaxLength));
        }
        else if (existing.Values.Any(s => s.Id != input.Id && string.Equals(s.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            result.Errors.Add(new Message("OpeningHours_Error_NameInUse", name));
        }

        if (input.Description?.Length > Schedule.DescriptionMaxLength)
        {
            result.Errors.Add(new Message("OpeningHours_Error_DescriptionTooLong", Schedule.DescriptionMaxLength));
        }

        if (input.ValidFrom is { } from && input.ValidTo is { } to && to < from)
        {
            result.Errors.Add(new Message("OpeningHours_Error_ValidityRange"));
        }

        ValidateWeek(input.Week, null, result);
        ValidatePeriods(input, result);
        ValidateOverrides(input, result);
        ValidateParent(input, existing, result);

        if (result.IsValid)
        {
            AddWarnings(input, existing, result);
        }

        return result;
    }

    /// <summary>Copies the input onto <paramref name="target"/>. Call only after a successful validation.</summary>
    public static void Apply(ScheduleInput input, Schedule target)
    {
        target.Name = input.Name.Trim();
        target.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        target.ValidFrom = input.ValidFrom;
        target.ValidTo = input.ValidTo;
        target.ParentId = input.ParentId;
        target.WeeklyWindows = ToWeeklyWindows(input.Week);
        target.SeasonalPeriods = input.SeasonalPeriods.Select(p => new SeasonalPeriod
        {
            Name = p.Name.Trim(),
            StartDate = p.StartDate!.Value,
            EndDate = p.EndDate!.Value,
            WeeklyWindows = ToWeeklyWindows(p.Week)
        }).ToList();
        target.Overrides = input.Overrides.Select(o => new DateOverride
        {
            StartDate = o.StartDate!.Value,
            EndDate = o.EndDate!.Value,
            Reason = string.IsNullOrWhiteSpace(o.Reason) ? null : o.Reason.Trim(),
            Windows = o.Closed
                ? []
                : Ranges(o.Windows).Select(r => new DayWindow { StartMinute = r.Start, EndMinute = r.End }).ToList()
        }).ToList();
    }

    /// <summary>Converts to an unsaved entity, e.g. for previews and warnings.</summary>
    public static Schedule ToEntity(ScheduleInput input)
    {
        var schedule = new Schedule { Id = input.Id ?? 0 };
        Apply(input, schedule);
        return schedule;
    }

    private static List<WeeklyWindow> ToWeeklyWindows(WeekInput week) =>
        week.Days.Where(d => d.Open)
            .SelectMany(d => Ranges(d.Windows).Select(r => new WeeklyWindow { DayOfWeek = d.Day, StartMinute = r.Start, EndMinute = r.End }))
            .ToList();

    private static IEnumerable<TimeRange> Ranges(IEnumerable<WindowInput> windows) =>
        windows.Select(w => w.TryGetRange(out var r) ? r : default).OrderBy(r => r.Start);

    private static void ValidateWeek(WeekInput week, string? periodName, ValidationResult result)
    {
        foreach (var day in week.Days.Where(d => d.Open))
        {
            var dayName = DayName(day.Day);
            var context = periodName is null ? dayName : $"{periodName}, {dayName}";
            if (day.Windows.Count == 0)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OpenDayWithoutWindows", context));
                continue;
            }

            ValidateWindows(day.Windows, context, result);
        }
    }

    private static void ValidateWindows(List<WindowInput> windows, string context, ValidationResult result)
    {
        var ranges = new List<TimeRange>();
        foreach (var window in windows)
        {
            if (!window.TryGetRange(out var range))
            {
                result.Errors.Add(new Message("OpeningHours_Error_TimeFormat", context, $"{window.Start}–{window.End}"));
            }
            else if (range.End <= range.Start)
            {
                result.Errors.Add(new Message("OpeningHours_Error_EndBeforeStart", context, range.ToString()));
            }
            else if (!range.IsValid)
            {
                result.Errors.Add(new Message("OpeningHours_Error_TimeStep", context, range.ToString(), TimeRange.Step));
            }
            else
            {
                ranges.Add(range);
            }
        }

        var sorted = ranges.OrderBy(r => r.Start).ToList();
        for (var i = 1; i < sorted.Count; i++)
        {
            if (sorted[i - 1].Overlaps(sorted[i]))
            {
                result.Errors.Add(new Message("OpeningHours_Error_WindowsOverlap", context, sorted[i - 1].ToString(), sorted[i].ToString()));
            }
        }
    }

    private static void ValidatePeriods(ScheduleInput input, ValidationResult result)
    {
        var valid = new List<SeasonalPeriodInput>();
        foreach (var period in input.SeasonalPeriods)
        {
            var name = period.Name.Trim();
            var label = name.Length == 0 ? "?" : name;
            if (name.Length == 0)
            {
                result.Errors.Add(new Message("OpeningHours_Error_PeriodNameRequired"));
            }
            else if (name.Length > SeasonalPeriod.NameMaxLength)
            {
                result.Errors.Add(new Message("OpeningHours_Error_NameTooLong", SeasonalPeriod.NameMaxLength));
            }

            if (period.StartDate is null || period.EndDate is null)
            {
                result.Errors.Add(new Message("OpeningHours_Error_PeriodDatesRequired", label));
            }
            else if (period.EndDate < period.StartDate)
            {
                result.Errors.Add(new Message("OpeningHours_Error_PeriodRange", label));
            }
            else
            {
                var other = valid.FirstOrDefault(p => p.StartDate <= period.EndDate && period.StartDate <= p.EndDate);
                if (other is not null)
                {
                    result.Errors.Add(new Message("OpeningHours_Error_PeriodsOverlap", label, other.Name.Trim()));
                }

                valid.Add(period);
            }

            ValidateWeek(period.Week, label, result);
        }
    }

    private static void ValidateOverrides(ScheduleInput input, ValidationResult result)
    {
        var valid = new List<DateOverrideInput>();
        foreach (var o in input.Overrides)
        {
            if (o.StartDate is null || o.EndDate is null)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OverrideDatesRequired"));
                continue;
            }

            var label = DateRange(o.StartDate.Value, o.EndDate.Value);
            if (o.EndDate < o.StartDate)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OverrideRange", label));
                continue;
            }

            if (o.Reason?.Length > DateOverride.ReasonMaxLength)
            {
                result.Errors.Add(new Message("OpeningHours_Error_ReasonTooLong", DateOverride.ReasonMaxLength));
            }

            var other = valid.FirstOrDefault(v => v.StartDate <= o.EndDate && o.StartDate <= v.EndDate);
            if (other is not null)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OverridesOverlap", label,
                    DateRange(other.StartDate!.Value, other.EndDate!.Value)));
            }

            valid.Add(o);

            if (!o.Closed)
            {
                if (o.Windows.Count == 0)
                {
                    result.Errors.Add(new Message("OpeningHours_Error_OverrideWithoutWindows", label));
                }
                else
                {
                    ValidateWindows(o.Windows, label, result);
                }
            }
        }
    }

    private static void ValidateParent(ScheduleInput input, IReadOnlyDictionary<int, Schedule> existing, ValidationResult result)
    {
        if (input.ParentId is not { } parentId)
        {
            return;
        }

        if (!existing.ContainsKey(parentId))
        {
            result.Errors.Add(new Message("OpeningHours_Error_ParentNotFound"));
            return;
        }

        // Walk up from the parent; reaching the edited schedule means a cycle (FR-013).
        var visited = new HashSet<int>();
        int? current = parentId;
        while (current is { } id && visited.Add(id))
        {
            if (input.Id is { } self && id == self)
            {
                result.Errors.Add(new Message("OpeningHours_Error_ParentCycle", existing[parentId].Name));
                return;
            }

            current = existing.TryGetValue(id, out var s) ? s.ParentId : null;
        }
    }

    private static void AddWarnings(ScheduleInput input, IReadOnlyDictionary<int, Schedule> existing, ValidationResult result)
    {
        foreach (var period in input.SeasonalPeriods)
        {
            if (OutsideValidity(input, period.StartDate!.Value, period.EndDate!.Value))
            {
                result.Warnings.Add(new Message("OpeningHours_Warning_PeriodOutsideValidity", period.Name.Trim()));
            }
        }

        foreach (var o in input.Overrides)
        {
            if (OutsideValidity(input, o.StartDate!.Value, o.EndDate!.Value))
            {
                result.Warnings.Add(new Message("OpeningHours_Warning_OverrideOutsideValidity", DateRange(o.StartDate.Value, o.EndDate.Value)));
            }
        }

        if (input.ParentId is not { } parentId)
        {
            return;
        }

        var parent = existing[parentId];
        var schedule = ToEntity(input);

        // Weekly windows are compared with the parent's base weekly hours (research R5).
        AddWeekWarnings(schedule.WeeklyWindows, parent, null, result);
        foreach (var period in schedule.SeasonalPeriods)
        {
            AddWeekWarnings(period.WeeklyWindows, parent, period.Name, result);
        }

        // Overrides are compared with the parent's effective hours on each date.
        var calculator = new OpeningHoursCalculator(existing);
        foreach (var o in schedule.Overrides.Where(o => o.Windows.Count > 0))
        {
            var days = Math.Min(o.EndDate.DayNumber - o.StartDate.DayNumber + 1, MaxWarningDays);
            foreach (var parentDay in calculator.GetRange(parentId, o.StartDate, days))
            {
                var outside = TimeRange.Subtract(o.Windows.Select(w => w.Range), parentDay.Windows);
                if (outside.Count > 0)
                {
                    result.Warnings.Add(new Message("OpeningHours_Warning_OutsideParent",
                        parentDay.Date.ToString("d", CultureInfo.CurrentCulture), string.Join(", ", outside), parent.Name));
                }
            }
        }
    }

    private static void AddWeekWarnings(List<WeeklyWindow> windows, Schedule parent, string? periodName, ValidationResult result)
    {
        foreach (var day in WeekInput.Order)
        {
            var own = OpeningHoursCalculator.WindowsOn(windows, day);
            var outside = TimeRange.Subtract(own, OpeningHoursCalculator.WindowsOn(parent.WeeklyWindows, day));
            if (outside.Count > 0)
            {
                var context = periodName is null ? DayName(day) : $"{periodName}, {DayName(day)}";
                result.Warnings.Add(new Message("OpeningHours_Warning_OutsideParent", context, string.Join(", ", outside), parent.Name));
            }
        }
    }

    private static bool OutsideValidity(ScheduleInput input, DateOnly start, DateOnly end) =>
        (input.ValidFrom is { } from && start < from) || (input.ValidTo is { } to && end > to);

    public static string DayName(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(day);

    public static string DateRange(DateOnly start, DateOnly end) =>
        start == end
            ? start.ToString("d", CultureInfo.CurrentCulture)
            : $"{start.ToString("d", CultureInfo.CurrentCulture)}–{end.ToString("d", CultureInfo.CurrentCulture)}";
}
