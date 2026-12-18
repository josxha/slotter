using Slotter.Time;

namespace Slotter.Components.Shared;

/// <summary>State of a duration field: a number and a unit for the stored minutes. Empty number = no value.</summary>
public sealed class DurationInput
{
    /// <summary>False until a value was shown or the user entered a number or picked a unit; until then the empty unit applies.</summary>
    private bool unitSet;

    /// <summary>The user cleared the number.</summary>
    private bool cleared;

    public int? Number { get; private set; }

    public TimeUnit Unit { get; private set; } = TimeUnit.Hours;

    public int? Minutes => Number is { } n ? TimeUnits.ToMinutes(n, Unit) : null;

    /// <summary>
    /// Shows <paramref name="minutes"/> set from outside in the largest dividing unit. Keeps number and unit if they give these minutes
    /// already, so a value entered as 60 minutes is not switched to 1 hour. An empty field that never had a value uses
    /// <paramref name="emptyUnit"/>. After the user cleared the number, the field stays empty while the bound value is
    /// <paramref name="emptyValue"/>, the value a required field stores for an empty number.
    /// </summary>
    public void Show(int? minutes, TimeUnit emptyUnit = TimeUnit.Hours, int? emptyValue = null)
    {
        var unchanged = Minutes == minutes || (cleared && minutes == emptyValue);
        if (!unchanged)
        {
            cleared = false;
            if (minutes is { } value)
            {
                (Number, Unit) = TimeUnits.Split(value);
                unitSet = true;
            }
            else
            {
                Number = null;
            }
        }

        if (!unitSet)
        {
            Unit = emptyUnit;
        }
    }

    /// <summary>Sets the number and returns the minutes.</summary>
    public int? SetNumber(int? number)
    {
        Number = number;
        cleared = number is null;
        unitSet = true;
        return Minutes;
    }

    /// <summary>Sets the unit and returns the minutes.</summary>
    public int? SetUnit(TimeUnit unit)
    {
        Unit = unit;
        unitSet = true;
        return Minutes;
    }
}
