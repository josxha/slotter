using Slotter.Time;

namespace Slotter.Components.Shared;

/// <summary>State of a duration field: a number and a unit for the stored minutes. Empty number = no value.</summary>
public sealed class DurationInput(IReadOnlyList<TimeUnit> units)
{
    public IReadOnlyList<TimeUnit> Units { get; } = units.Contains(TimeUnit.Minutes) ? units : throw new ArgumentException("Minutes are required.", nameof(units));

    public int? Number { get; private set; }

    /// <summary>The unit; hours for an empty field if allowed, else minutes.</summary>
    public TimeUnit Unit { get; private set; } = units.Contains(TimeUnit.Hours) ? TimeUnit.Hours : TimeUnit.Minutes;

    public int? Minutes => Number is { } n ? TimeUnits.ToMinutes(n, Unit) : null;

    /// <summary>
    /// Shows <paramref name="minutes"/> set from outside in the largest dividing unit. Keeps number and unit if they give these minutes
    /// already, so a value entered as 60 minutes is not switched to 1 hour.
    /// </summary>
    public void Show(int? minutes)
    {
        if (Minutes == minutes)
        {
            return;
        }

        if (minutes is { } value)
        {
            (Number, Unit) = TimeUnits.Split(value, Units);
        }
        else
        {
            Number = null;
        }
    }

    /// <summary>Sets the number and returns the minutes.</summary>
    public int? SetNumber(int? number)
    {
        Number = number;
        return Minutes;
    }

    /// <summary>Sets the unit and returns the minutes.</summary>
    public int? SetUnit(TimeUnit unit)
    {
        Unit = unit;
        return Minutes;
    }
}
