namespace Slotter.Time;

/// <summary>Unit of a duration entered in a form. The value is the unit's length in minutes.</summary>
public enum TimeUnit
{
    Minutes = 1,
    Hours = 60,
    Days = 1440,
}

/// <summary>Conversion between stored minutes and number plus unit. No validation; the rules of each field check the minutes.</summary>
public static class TimeUnits
{
    /// <summary>Minutes, hours and days.</summary>
    public static IReadOnlyList<TimeUnit> All { get; } = [TimeUnit.Minutes, TimeUnit.Hours, TimeUnit.Days];

    /// <summary>The units not longer than <paramref name="maxMinutes"/>, at least minutes: a field up to 240 minutes gets minutes and hours.</summary>
    public static IReadOnlyList<TimeUnit> UpTo(int maxMinutes) => [.. All.Where(u => u == TimeUnit.Minutes || (int)u <= maxMinutes)];

    /// <summary>
    /// <paramref name="minutes"/> in the largest of <paramref name="units"/> (default: all) that divides it without remainder;
    /// 0 is 0 minutes. Minutes are used if no other unit divides it.
    /// </summary>
    public static (int Value, TimeUnit Unit) Split(int minutes, IEnumerable<TimeUnit>? units = null)
    {
        var unit = minutes == 0
            ? TimeUnit.Minutes
            : (units ?? All).Where(u => minutes % (int)u == 0).DefaultIfEmpty(TimeUnit.Minutes).Max();
        return (minutes / (int)unit, unit);
    }

    /// <summary>Minutes of <paramref name="value"/> in <paramref name="unit"/>, capped at the range of <see cref="int"/>.</summary>
    public static int ToMinutes(int value, TimeUnit unit) => (int)Math.Clamp((long)value * (int)unit, int.MinValue, int.MaxValue);
}
