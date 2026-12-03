using Slotter.Common;
namespace Slotter.OpeningHours;

/// <summary>Validates a <see cref="ScheduleInput"/> against FR-002 to FR-013 and computes warnings (FR-012).</summary>
public static class ScheduleValidator
{
    /// <summary>Maximum number of days of a period or override checked against the parent (warnings only).</summary>
    private const int MaxWarningDays = 366;

    /// <param name="existing">Stored schedules by id, including the edited one; must contain the parent chain.</param>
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
        else if (existing.Values.Any(s => s.Id != input.Id && s.NormalizedName == Schedule.Normalize(name)))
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

    private static void ValidateWeek(WeekInput week, string? period, ValidationResult result)
    {
        foreach (var day in week.Days.Where(d => d.Open))
        {
            var where = new Where(day.Day, period);
            if (day.Windows.Count == 0)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OpenDayWithoutWindows", where));
                continue;
            }

            ValidateWindows(day.Windows, where, result);
        }
    }

    private static void ValidateWindows(List<WindowInput> windows, Where where, ValidationResult result)
    {
        var ranges = new List<TimeRange>();
        foreach (var window in windows)
        {
            if (!window.TryGetRange(out var range))
            {
                result.Errors.Add(new Message("OpeningHours_Error_TimeFormat", where, $"{window.Start}–{window.End}"));
            }
            else if (range.End <= range.Start)
            {
                result.Errors.Add(new Message("OpeningHours_Error_EndBeforeStart", where, range));
            }
            else if (!range.IsValid)
            {
                result.Errors.Add(new Message("OpeningHours_Error_TimeStep", where, range, TimeRange.Step));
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
                result.Errors.Add(new Message("OpeningHours_Error_WindowsOverlap", where, sorted[i - 1], sorted[i]));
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
        var valid = new List<DateSpan>();
        foreach (var o in input.Overrides)
        {
            if (o.StartDate is null || o.EndDate is null)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OverrideDatesRequired"));
                continue;
            }

            var span = new DateSpan(o.StartDate.Value, o.EndDate.Value);
            if (span.End < span.Start)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OverrideRange", span));
                continue;
            }

            if (o.Reason?.Length > DateOverride.ReasonMaxLength)
            {
                result.Errors.Add(new Message("OpeningHours_Error_ReasonTooLong", DateOverride.ReasonMaxLength));
            }

            var other = valid.FirstOrDefault(v => v.Start <= span.End && span.Start <= v.End);
            if (other != default)
            {
                result.Errors.Add(new Message("OpeningHours_Error_OverridesOverlap", span, other));
            }

            valid.Add(span);

            if (!o.Closed)
            {
                if (o.Windows.Count == 0)
                {
                    result.Errors.Add(new Message("OpeningHours_Error_OverrideWithoutWindows", span));
                }
                else
                {
                    ValidateWindows(o.Windows, new Where(Override: span), result);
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
        var schedule = input.ToEntity();

        foreach (var period in schedule.SeasonalPeriods.Where(p => OutsideValidity(input, p.StartDate, p.EndDate)))
        {
            result.Warnings.Add(new Message("OpeningHours_Warning_PeriodOutsideValidity", period.Name));
        }

        foreach (var o in schedule.Overrides.Where(o => OutsideValidity(input, o.StartDate, o.EndDate)))
        {
            result.Warnings.Add(new Message("OpeningHours_Warning_OverrideOutsideValidity", new DateSpan(o.StartDate, o.EndDate)));
        }

        if (input.ParentId is not { } parentId)
        {
            return;
        }

        var parent = existing[parentId];
        var calculator = new OpeningHoursCalculator(existing);

        // Base windows apply on dates without period or override: compare with the parent's base hours (R5).
        foreach (var day in WeekInput.Order)
        {
            var outside = TimeRange.Subtract(
                OpeningHoursCalculator.WindowsOn(schedule.WeeklyWindows, day),
                OpeningHoursCalculator.WindowsOn(parent.WeeklyWindows, day));
            if (outside.Count > 0)
            {
                result.Warnings.Add(new Message("OpeningHours_Warning_OutsideParent", new Where(day), outside, parent.Name));
            }
        }

        // Periods and overrides apply on known dates: compare with the parent's effective hours on these dates,
        // one warning per period weekday or per override.
        foreach (var period in schedule.SeasonalPeriods)
        {
            var dates = Dates(period.StartDate, period.EndDate);
            foreach (var group in dates.GroupBy(d => d.DayOfWeek))
            {
                var own = OpeningHoursCalculator.WindowsOn(period.WeeklyWindows, group.Key);
                AddDateWarning(calculator, parentId, parent.Name, group, _ => own, new Where(group.Key, period.Name), result);
            }
        }

        foreach (var o in schedule.Overrides.Where(o => o.Windows.Count > 0))
        {
            var own = TimeRange.Normalize(o.Windows.Select(w => w.Range));
            AddDateWarning(calculator, parentId, parent.Name, Dates(o.StartDate, o.EndDate), _ => own,
                new Where(Override: new DateSpan(o.StartDate, o.EndDate)), result);
        }
    }

    private static void AddDateWarning(
        OpeningHoursCalculator calculator, int parentId, string parentName, IEnumerable<DateOnly> dates,
        Func<DateOnly, List<TimeRange>> own, Where where, ValidationResult result)
    {
        var outside = new List<TimeRange>();
        var affected = new List<DateOnly>();
        foreach (var date in dates)
        {
            var missing = TimeRange.Subtract(own(date), calculator.GetDay(parentId, date).Windows);
            if (missing.Count > 0)
            {
                outside.AddRange(missing);
                affected.Add(date);
            }
        }

        if (affected.Count > 0)
        {
            result.Warnings.Add(new Message("OpeningHours_Warning_OutsideParentOnDays",
                where, TimeRange.Normalize(outside), parentName, affected.Count, new DateSpan(affected[0], affected[^1])));
        }
    }

    private static IEnumerable<DateOnly> Dates(DateOnly start, DateOnly end) =>
        Enumerable.Range(0, Math.Min(end.DayNumber - start.DayNumber + 1, MaxWarningDays)).Select(start.AddDays);

    private static bool OutsideValidity(ScheduleInput input, DateOnly start, DateOnly end) =>
        (input.ValidFrom is { } from && start < from) || (input.ValidTo is { } to && end > to);
}
