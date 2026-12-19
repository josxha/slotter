namespace Slotter.Backups;

/// <summary>Settings of this installation; exactly one row (<see cref="SingletonId"/>), created by the migration.</summary>
public sealed class InstanceSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    /// <summary>Identifies this installation in backups; a restore from the same instance matches records by ID.</summary>
    public Guid InstanceId { get; set; }
}

public enum BackupFrequency
{
    Off,
    Hourly,
    Daily,
    Weekly,
}

/// <summary>Schedule and retention of scheduled backups; exactly one row (<see cref="SingletonId"/>), created by the migration.</summary>
public sealed class BackupSchedule
{
    public const int SingletonId = 1;
    public const int DefaultKeepLast = 14;

    public int Id { get; set; } = SingletonId;

    public BackupFrequency Frequency { get; set; }

    /// <summary>Hours between backups for <see cref="BackupFrequency.Hourly"/> (1–24).</summary>
    public int IntervalHours { get; set; } = 24;

    /// <summary>Local time of day for daily and weekly backups.</summary>
    public TimeOnly Time { get; set; } = new(3, 0);

    public DayOfWeek Weekday { get; set; } = DayOfWeek.Sunday;

    /// <summary>Selected sections (dependencies are added when the backup runs).</summary>
    public List<BackupSection> Sections { get; set; } = [.. BackupCatalog.DefaultSections];

    public bool WithoutSecrets { get; set; }

    /// <summary>Number of scheduled backups kept (1–1000).</summary>
    public int KeepLast { get; set; } = DefaultKeepLast;

    /// <summary>Backups of any kind older than this many days are deleted (1–3650); null keeps them.</summary>
    public int? MaxAgeDays { get; set; }
}

/// <summary>Local key of a record restored from another instance, so a later restore of the same backup matches it.</summary>
public sealed class BackupOrigin
{
    public long Id { get; set; }

    public Guid SourceInstanceId { get; set; }

    public string Table { get; set; } = "";

    /// <summary>Primary key in the source instance (JSON array of the key values).</summary>
    public string SourceKey { get; set; } = "";

    /// <summary>Primary key in this instance (JSON array of the key values).</summary>
    public string LocalKey { get; set; } = "";
}

/// <summary>Claims one scheduled time; the unique key lets only one instance run it.</summary>
public sealed class BackupRun
{
    /// <summary>Scheduled time (UTC).</summary>
    public DateTime ScheduledFor { get; set; }

    public DateTime StartedAt { get; set; }
}
