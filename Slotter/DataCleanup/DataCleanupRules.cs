namespace Slotter.DataCleanup;

/// <summary>Data types the cleanup handles. Values are stored in the event log.</summary>
public enum DataCleanupSection
{
    Accounts,
    Bookings,
    Events,
    BlockedTimes,
    EventLog,
    MaterialSales,
}

/// <summary>
/// <see cref="Anonymize"/> keeps records without personal data; for accounts it means "keep owned data" (anonymized).
/// <see cref="Delete"/> deletes them; for accounts "delete owned data".
/// </summary>
public enum DataCleanupMode
{
    Anonymize,
    Delete,
}

public sealed record DataCleanupRequest(DataCleanupSection Section, DataCleanupMode Mode, DateOnly Cutoff);

public enum DataCleanupProblem
{
    NotPermitted,
    CutoffInFuture,
    CutoffTooRecent,
    ModeNotSupported,
    Failed,
}

/// <summary>Number of affected records, or the problem.</summary>
public sealed record DataCleanupResult(int Count, DataCleanupProblem? Problem = null)
{
    public bool Succeeded => Problem is null;

    public static DataCleanupResult Fail(DataCleanupProblem problem) => new(0, problem);
}

/// <summary>Cutoff and mode rules, free of EF Core.</summary>
public static class DataCleanupRules
{
    /// <summary>Default cutoff: one year before today.</summary>
    public static DateOnly DefaultCutoff(DateOnly today) => today.AddYears(-1);

    /// <summary>Blocked times and event log entries hold no statistics; they can only be deleted.</summary>
    public static bool HasModes(DataCleanupSection section) => section is not (DataCleanupSection.BlockedTimes or DataCleanupSection.EventLog);

    /// <summary>Accounts need a cutoff at least this many days back, so one wrong date does not delete every account.</summary>
    public const int MinAccountInactivityDays = 30;

    /// <summary>Latest allowed cutoff: today, for accounts <see cref="MinAccountInactivityDays"/> before today.</summary>
    public static DateOnly MaxCutoff(DataCleanupSection section, DateOnly today) =>
        section == DataCleanupSection.Accounts ? today.AddDays(-MinAccountInactivityDays) : today;

    public static DataCleanupProblem? Check(DataCleanupRequest request, DateOnly today) =>
        request.Cutoff > today ? DataCleanupProblem.CutoffInFuture
        : request.Cutoff > MaxCutoff(request.Section, today) ? DataCleanupProblem.CutoffTooRecent
        : !HasModes(request.Section) && request.Mode != DataCleanupMode.Delete ? DataCleanupProblem.ModeNotSupported
        : null;

    /// <summary>Start of the cutoff day as local wall-clock time, for local fields (booking, event and blocked time ends).</summary>
    public static DateTime LocalStart(DateOnly cutoff) => cutoff.ToDateTime(TimeOnly.MinValue);

    /// <summary>
    /// Start of the cutoff day in UTC, for UTC fields (account activity, event log, material sales). If a daylight saving switch skips midnight,
    /// the first valid local time of that day counts.
    /// </summary>
    public static DateTime UtcStart(DateOnly cutoff, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(LocalStart(cutoff), DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(15);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
