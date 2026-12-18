using Slotter.Bookables;

namespace Slotter.Components.Pages.Bookables;

/// <summary>State of the cancellation deadline field: a number and a unit for the stored minutes. Empty number = no deadline.</summary>
public sealed class DeadlineInput
{
    public int? Number { get; private set; }

    public DeadlineUnit Unit { get; private set; } = DeadlineUnit.Hours;

    public int? Minutes => Number is { } n ? DeadlineUnits.ToMinutes(n, Unit) : null;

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
            (Number, Unit) = DeadlineUnits.Split(value);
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
    public int? SetUnit(DeadlineUnit unit)
    {
        Unit = unit;
        return Minutes;
    }
}
