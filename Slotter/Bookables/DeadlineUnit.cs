namespace Slotter.Bookables;

/// <summary>Unit of the cancellation deadline in the resource form. The value is the unit's length in minutes.</summary>
public enum DeadlineUnit
{
    Minutes = 1,
    Hours = 60,
    Days = 1440,
}

/// <summary>Conversion between stored minutes and number plus unit. No validation; the resource rules check the minutes.</summary>
public static class DeadlineUnits
{
    /// <summary>Units from largest to smallest.</summary>
    private static readonly DeadlineUnit[] Descending = [DeadlineUnit.Days, DeadlineUnit.Hours, DeadlineUnit.Minutes];

    /// <summary><paramref name="minutes"/> in the largest unit that divides it without remainder; 0 is 0 minutes.</summary>
    public static (int Value, DeadlineUnit Unit) Split(int minutes)
    {
        var unit = minutes == 0 ? DeadlineUnit.Minutes : Descending.First(u => minutes % (int)u == 0);
        return (minutes / (int)unit, unit);
    }

    /// <summary>Minutes of <paramref name="value"/> in <paramref name="unit"/>, capped at <see cref="int.MaxValue"/>.</summary>
    public static int ToMinutes(int value, DeadlineUnit unit) => (int)Math.Clamp((long)value * (int)unit, int.MinValue, int.MaxValue);
}
