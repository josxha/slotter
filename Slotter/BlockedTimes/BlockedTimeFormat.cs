using Microsoft.Extensions.Localization;
using Slotter.Bookings;

namespace Slotter.BlockedTimes;

/// <summary>Period and reason of a blocked time that cancelled a booking; stated in the cancellation email.</summary>
public sealed record BlockedTimeCause(DateTime Start, DateTime? End, string Reason,
    IReadOnlyDictionary<string, Localization.ContentTranslation>? ReasonTranslations = null)
{
    /// <summary>The reason in the current UI language: for an event block, the event's translated name.</summary>
    public string LocalReason => ReasonTranslations is null ? Reason : Localization.Localized.LocalName(Reason, ReasonTranslations);
}

/// <summary>Display of blocked times in the current culture.</summary>
public static class BlockedTimeFormat
{
    /// <summary>The interval as for bookings, or "from … until further notice" for an open end.</summary>
    public static string Period(DateTime start, DateTime? end, IStringLocalizer localizer) =>
        end is { } e
            ? BookingFormat.Interval(start, e)
            : localizer["BlockedTime_OpenPeriod", BookingFormat.DayTime(start)];

    /// <summary>Text of a problem: resx <c>BlockedTime_Problem_{Code}</c>; {0} is the reason length limit, {1} the instance limit.</summary>
    public static string Problem(BlockedTimeProblem problem, IStringLocalizer localizer) =>
        localizer[$"BlockedTime_Problem_{problem.Code}", BlockedTime.ReasonMaxLength, BlockedTime.MaxInstances];

    /// <summary>Culture-independent period for the event log.</summary>
    public static string InvariantPeriod(DateTime start, DateTime? end) =>
        end is { } e
            ? BookingFormat.InvariantInterval(start, e)
            : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{start:yyyy-MM-dd HH:mm} –");
}
