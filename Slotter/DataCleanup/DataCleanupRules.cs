namespace Slotter.DataCleanup;

/// <summary>Data types the cleanup handles. Values are stored in the event log.</summary>
public enum DataCleanupSection
{
    Accounts,
    Bookings,
    Events,
    BlockedTimes,
    EventLog,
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

    public static DataCleanupProblem? Check(DataCleanupRequest request, DateOnly today) =>
        request.Cutoff > today ? DataCleanupProblem.CutoffInFuture
        : !HasModes(request.Section) && request.Mode != DataCleanupMode.Delete ? DataCleanupProblem.ModeNotSupported
        : null;

    /// <summary>Start of the cutoff day as local wall-clock time, for local fields (booking, event and blocked time ends).</summary>
    public static DateTime LocalStart(DateOnly cutoff) => cutoff.ToDateTime(TimeOnly.MinValue);

    /// <summary>Start of the cutoff day in UTC, for UTC fields (account activity, event log).</summary>
    public static DateTime UtcStart(DateOnly cutoff, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(LocalStart(cutoff), DateTimeKind.Unspecified), zone);
}
