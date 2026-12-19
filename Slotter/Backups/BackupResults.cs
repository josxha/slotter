namespace Slotter.Backups;

public enum BackupProblem
{
    NotPermitted,
    NotFound,
    Damaged,
    NewerFormat,
    WrongPassword,
    PasswordTooShort,
    Failed,
    RestoreRunning,
    OwnAccountRemoved,
    NoAdministrator,
    RecordFailed,
    InvalidInterval,
    InvalidKeepLast,
    InvalidMaxAge,
    NoSections,
    TooLarge,
}

/// <param name="FileName">File name in the backup directory; identifies the backup.</param>
/// <param name="CreatedAt">Creation time (UTC).</param>
public sealed record BackupInfo(string FileName, DateTime CreatedAt, BackupKind Kind, IReadOnlyList<BackupSection> Sections, long Size,
    string SlotterVersion, int FormatVersion, bool WithoutSecrets, Guid InstanceId);

/// <summary>Outcome of a backup operation: a value or a problem with a message for the user.</summary>
public sealed record BackupResult<T>(T? Value, BackupProblem? Problem = null, string? Message = null)
{
    public bool Succeeded => Problem is null;

    public static BackupResult<T> Fail(BackupProblem problem, string? message = null) => new(default, problem, message);
}

public sealed record RestoreRequest(IReadOnlyList<BackupSection> Sections, IReadOnlyDictionary<BackupSection, SectionStrategy> Strategies);

public sealed record RestorePreview(BackupInfo Backup, IReadOnlyList<BackupSection> Sections, IReadOnlyList<RestoreSectionPreview> Previews);

/// <param name="Counts">Restored (added, changed or deleted) records per section.</param>
public sealed record RestoreOutcome(IReadOnlyDictionary<BackupSection, int> Counts, string SafetyBackup);

/// <summary>Thrown by writing transactions while a restore runs.</summary>
public sealed class MaintenanceException() : InvalidOperationException("A restore is running. Try again in a few minutes.");
