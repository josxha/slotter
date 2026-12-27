using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Backups;

/// <summary>
/// Creates, lists, downloads, deletes and restores backups, and keeps the schedule. Methods with an actor check its permissions;
/// the <c>System</c> variants are for the scheduler and the command line.
/// </summary>
public sealed partial class BackupService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    BackupModelProvider modelProvider,
    PermissionStore permissions,
    IEventRecorder events,
    IOptions<BackupOptions> options,
    IOptions<Configuration.AppOptions> app,
    IHostEnvironment environment,
    LocalClock clock,
    IOptionsMonitor<EventLogOptions> eventLogOptions,
    MaintenanceMonitor maintenance,
    ILogger<BackupService> logger)
{
    private static readonly ConcurrentDictionary<string, (DateTime Modified, long Size, BackupManifest Manifest)> ManifestCache = new();

    public string Directory => Path.GetFullPath(options.Value.Directory, environment.ContentRootPath);

    public long MaxUploadBytes => options.Value.MaxUploadMegabytes * 1024L * 1024L;

    public Task<bool> CanManageAsync(ClaimsPrincipal actor, CancellationToken ct = default) => HasAsync(actor, Permissions.ManageBackups, ct);

    public Task<bool> CanRestoreAsync(ClaimsPrincipal actor, CancellationToken ct = default) => HasAsync(actor, Permissions.RestoreBackups, ct);

    // ---- List ----

    public async Task<BackupResult<IReadOnlyList<BackupInfo>>> ListAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        await CanManageAsync(actor, ct) || await CanRestoreAsync(actor, ct)
            ? new BackupResult<IReadOnlyList<BackupInfo>>(await ListCoreAsync(ct))
            : BackupResult<IReadOnlyList<BackupInfo>>.Fail(BackupProblem.NotPermitted);

    internal async Task<IReadOnlyList<BackupInfo>> ListCoreAsync(CancellationToken ct)
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        var result = new List<BackupInfo>();
        foreach (var path in System.IO.Directory.EnumerateFiles(Directory, "slotter-*.zip"))
        {
            if (await InfoAsync(path, ct) is { } info)
            {
                result.Add(info);
            }
        }

        return result.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.FileName, StringComparer.Ordinal).ToList();
    }

    private async Task<BackupInfo?> InfoAsync(string path, CancellationToken ct)
    {
        var file = new FileInfo(path);
        if (!file.Exists || KindOf(file.Name) is not { } kind)
        {
            return null;
        }

        BackupManifest manifest;
        if (ManifestCache.TryGetValue(path, out var cached) && cached.Modified == file.LastWriteTimeUtc && cached.Size == file.Length)
        {
            manifest = cached.Manifest;
        }
        else
        {
            try
            {
                await using var stream = file.OpenRead();
                manifest = await BackupFormat.ReadManifestAsync(stream, ct);
            }
            catch (Exception e) when (e is BackupFormatException or IOException)
            {
                logger.LogWarning(e, "Skipping backup file {File}: not readable.", file.Name);
                return null;
            }

            ManifestCache[path] = (file.LastWriteTimeUtc, file.Length, manifest);
        }

        return new BackupInfo(file.Name, manifest.CreatedAt, kind, manifest.Sections.Select(s => s.Name).ToList(), file.Length,
            manifest.SlotterVersion, manifest.FormatVersion, manifest.WithoutSecrets, manifest.InstanceId);
    }

    // ---- Create ----

    public async Task<BackupResult<BackupInfo>> CreateAsync(ClaimsPrincipal actor, IReadOnlyCollection<BackupSection> sections, bool withoutSecrets,
        CancellationToken ct = default)
    {
        if (!await CanManageAsync(actor, ct))
        {
            return BackupResult<BackupInfo>.Fail(BackupProblem.NotPermitted);
        }

        return await CreateCoreAsync(EventActor.From(actor), BackupKind.OneTime, sections, withoutSecrets, ct);
    }

    /// <summary>Creates a backup without an acting user (scheduled backups, command line, before a restore).</summary>
    internal Task<BackupResult<BackupInfo>> CreateAsSystemAsync(BackupKind kind, IReadOnlyCollection<BackupSection> sections, bool withoutSecrets,
        CancellationToken ct = default) =>
        CreateCoreAsync(null, kind, sections, withoutSecrets, ct);

    private async Task<BackupResult<BackupInfo>> CreateCoreAsync(EventActor? actor, BackupKind kind, IReadOnlyCollection<BackupSection> selected,
        bool withoutSecrets, CancellationToken ct)
    {
        var sections = BackupCatalog.WithDependencies(selected);
        if (sections.Count == 0)
        {
            return BackupResult<BackupInfo>.Fail(BackupProblem.NoSections);
        }

        string? temp = null;
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var path = NewPath(kind);
            temp = path + ".tmp";
            await using (var db = await dbFactory.CreateDbContextAsync(ct))
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await BackupExporter.WriteAsync(db, modelProvider.Model, output, sections, withoutSecrets, kind, clock.UtcNow, ct);
            }

            File.Move(temp, path);
            temp = null;
            var info = (await InfoAsync(path, ct))!;
            await RecordAsync(EventTypes.System.BackupCreated, actor, Details(info.FileName, (EventDetailKeys.Kind, kind.ToString()),
                (EventDetailKeys.Sections, string.Join(", ", sections))), ct);
            return new BackupResult<BackupInfo>(info);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Backup ({Kind}) failed.", kind);
            await RecordAsync(EventTypes.System.BackupFailed, actor, new Dictionary<string, string>
            {
                [EventDetailKeys.Kind] = kind.ToString(),
                [EventDetailKeys.Error] = e.Message,
            }, ct, EventLevel.Error);
            return BackupResult<BackupInfo>.Fail(BackupProblem.Failed, e.Message);
        }
        finally
        {
            if (temp is not null)
            {
                TryDelete(temp);
            }
        }
    }

    private string NewPath(BackupKind kind)
    {
        var stamp = clock.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var suffix = KindName(kind);
        var path = Path.Combine(Directory, $"slotter-{stamp}-{suffix}.zip");
        for (var i = 2; File.Exists(path) || File.Exists(path + ".tmp"); i++)
        {
            path = Path.Combine(Directory, $"slotter-{stamp}-{i}-{suffix}.zip");
        }

        return path;
    }

    // ---- Delete ----

    public async Task<BackupResult<bool>> DeleteAsync(ClaimsPrincipal actor, string fileName, CancellationToken ct = default)
    {
        if (!await CanManageAsync(actor, ct))
        {
            return BackupResult<bool>.Fail(BackupProblem.NotPermitted);
        }

        if (PathOf(fileName) is not { } path)
        {
            return BackupResult<bool>.Fail(BackupProblem.NotFound);
        }

        File.Delete(path);
        ManifestCache.TryRemove(path, out _);
        await RecordAsync(EventTypes.System.BackupDeleted, EventActor.From(actor), Details(fileName), ct);
        return new BackupResult<bool>(true);
    }

    // ---- Download ----

    /// <summary>Checks the request and returns a writer of the file content; encrypted with <paramref name="password"/> if given.</summary>
    public async Task<BackupResult<Func<Stream, CancellationToken, Task>>> DownloadAsync(ClaimsPrincipal actor, string fileName, string? password,
        CancellationToken ct = default)
    {
        if (!await CanManageAsync(actor, ct))
        {
            return BackupResult<Func<Stream, CancellationToken, Task>>.Fail(BackupProblem.NotPermitted);
        }

        if (PathOf(fileName) is not { } path)
        {
            return BackupResult<Func<Stream, CancellationToken, Task>>.Fail(BackupProblem.NotFound);
        }

        var encrypted = !string.IsNullOrEmpty(password);
        if (encrypted && password!.Length < BackupEncryption.MinPasswordLength)
        {
            return BackupResult<Func<Stream, CancellationToken, Task>>.Fail(BackupProblem.PasswordTooShort);
        }

        await RecordAsync(EventTypes.System.BackupDownloaded, EventActor.From(actor),
            Details(fileName, (EventDetailKeys.Encryption, encrypted ? "Encrypted" : "Plain")), ct);
        return new BackupResult<Func<Stream, CancellationToken, Task>>(async (output, token) =>
        {
            await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            if (encrypted)
            {
                await BackupEncryption.EncryptAsync(input, output, password!, token);
            }
            else
            {
                await input.CopyToAsync(output, token);
            }
        });
    }

    public static string DownloadName(string fileName, bool encrypted) => encrypted ? fileName + ".enc" : fileName;

    // ---- Upload ----

    /// <summary>Stores an uploaded backup (plain or encrypted with <paramref name="password"/>) as kind "uploaded" after checking it.</summary>
    public async Task<BackupResult<BackupInfo>> UploadAsync(ClaimsPrincipal actor, Stream content, string? password, CancellationToken ct = default)
    {
        if (!await CanRestoreAsync(actor, ct))
        {
            return BackupResult<BackupInfo>.Fail(BackupProblem.NotPermitted);
        }

        return await StoreAsync(content, password, ct);
    }

    internal async Task<BackupResult<BackupInfo>> StoreAsync(Stream content, string? password, CancellationToken ct)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var path = NewPath(BackupKind.Uploaded);
        var temp = path + ".tmp";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true))
            {
                var limited = new LimitedStream(content, MaxUploadBytes);
                await limited.CopyToAsync(file, ct);
                file.Position = 0;
                if (BackupEncryption.IsEncrypted(file))
                {
                    var plain = temp + ".plain";
                    await using (var output = new FileStream(plain, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true))
                    {
                        await BackupEncryption.DecryptAsync(file, output, password ?? "", ct);
                    }

                    file.Close();
                    File.Move(plain, temp, overwrite: true);
                }
            }

            await using (var check = File.OpenRead(temp))
            {
                await BackupFormat.VerifyAsync(check, ct);
            }

            File.Move(temp, path);
            return new BackupResult<BackupInfo>((await InfoAsync(path, ct))!);
        }
        catch (BackupFormatException e)
        {
            return BackupResult<BackupInfo>.Fail(e.Problem, e.Message);
        }
        catch (LimitExceededException)
        {
            return BackupResult<BackupInfo>.Fail(BackupProblem.TooLarge);
        }
        finally
        {
            TryDelete(temp);
            TryDelete(temp + ".plain");
        }
    }

    // ---- Restore ----

    public async Task<BackupResult<RestorePreview>> PreviewAsync(ClaimsPrincipal actor, string fileName, IReadOnlyCollection<BackupSection> sections,
        CancellationToken ct = default)
    {
        if (!await CanRestoreAsync(actor, ct))
        {
            return BackupResult<RestorePreview>.Fail(BackupProblem.NotPermitted);
        }

        if (PathOf(fileName) is not { } path || await InfoAsync(path, ct) is not { } info)
        {
            return BackupResult<RestorePreview>.Fail(BackupProblem.NotFound);
        }

        try
        {
            await using var file = File.OpenRead(path);
            var manifest = await BackupFormat.VerifyAsync(file, ct);
            var selected = Selected(manifest, sections);
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            file.Position = 0;
            var engine = await RestoreEngine.PlanAsync(db, modelProvider.Model, manifest, BackupFormat.ReadAsync(file, selected, ct), selected,
                EventLogCutoff, ct);
            return new BackupResult<RestorePreview>(new RestorePreview(info, selected, engine.Preview()));
        }
        catch (BackupFormatException e)
        {
            return BackupResult<RestorePreview>.Fail(e.Problem, e.Message);
        }
        catch (RestoreRecordException e)
        {
            return BackupResult<RestorePreview>.Fail(BackupProblem.RecordFailed, e.Message);
        }
    }

    public async Task<BackupResult<RestoreOutcome>> RestoreAsync(ClaimsPrincipal actor, string fileName, RestoreRequest request, CancellationToken ct = default)
    {
        if (!await CanRestoreAsync(actor, ct))
        {
            return BackupResult<RestoreOutcome>.Fail(BackupProblem.NotPermitted);
        }

        return PathOf(fileName) is { } path
            ? await RestoreCoreAsync(path, EventActor.From(actor), actor.UserId(), request, ct)
            : BackupResult<RestoreOutcome>.Fail(BackupProblem.NotFound);
    }

    /// <summary>Restore from any file without an acting user (command line). The rules about the restoring user do not apply.</summary>
    internal Task<BackupResult<RestoreOutcome>> RestoreAsSystemAsync(string path, RestoreRequest request, CancellationToken ct) =>
        RestoreCoreAsync(path, null, null, request, ct);

    private async Task<BackupResult<RestoreOutcome>> RestoreCoreAsync(string path, EventActor? actor, string? actorId, RestoreRequest request,
        CancellationToken ct)
    {
        var fileName = Path.GetFileName(path);
        BackupManifest manifest;
        try
        {
            await using var check = File.OpenRead(path);
            manifest = await BackupFormat.VerifyAsync(check, ct);
        }
        catch (BackupFormatException e)
        {
            return await RestoreFailedAsync(fileName, actor, e.Problem, e.Message, ct);
        }

        await using var running = await BeginMaintenanceAsync(ct);
        if (running is null)
        {
            return BackupResult<RestoreOutcome>.Fail(BackupProblem.RestoreRunning);
        }

        try
        {
            await WaitForRunningWritesAsync(ct);
            var safety = await CreateCoreAsync(null, BackupKind.BeforeRestore, Enum.GetValues<BackupSection>(), withoutSecrets: false, ct);
            if (!safety.Succeeded)
            {
                return await RestoreFailedAsync(fileName, actor, BackupProblem.Failed, safety.Message, ct);
            }

            var selected = Selected(manifest, request.Sections);
            IReadOnlyDictionary<BackupSection, int> counts;
            await using (var db = await dbFactory.CreateDbContextAsync(ct))
            {
                db.IgnoreMaintenance = true;
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await using var file = File.OpenRead(path);
                var engine = await RestoreEngine.PlanAsync(db, modelProvider.Model, manifest, BackupFormat.ReadAsync(file, selected, ct), selected,
                    EventLogCutoff, ct);
                counts = await engine.ApplyAsync(request.Strategies, app.Value.ContentLanguage, ct);
                await engine.SaveOriginsAsync(ct);
                if (await LockoutAsync(db, actorId, ct) is { } lockout)
                {
                    await tx.RollbackAsync(ct);
                    return await RestoreFailedAsync(fileName, actor, lockout, null, ct);
                }

                await tx.CommitAsync(ct);
            }

            await RecordAsync(EventTypes.System.BackupRestored, actor, Details(fileName,
                (EventDetailKeys.Counts, string.Join(", ", counts.Select(c => $"{c.Key}: {c.Value}")))), ct);
            return new BackupResult<RestoreOutcome>(new RestoreOutcome(counts, safety.Value!.FileName));
        }
        catch (RestoreRecordException e)
        {
            return await RestoreFailedAsync(fileName, actor, BackupProblem.RecordFailed, e.Message, ct);
        }
        catch (BackupFormatException e)
        {
            return await RestoreFailedAsync(fileName, actor, e.Problem, e.Message, ct);
        }

    }

    /// <summary>
    /// Writes that passed the maintenance check before maintenance began may still run. Taking the write lock once waits
    /// for them, so the safety backup contains them.
    /// </summary>
    private async Task WaitForRunningWritesAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.IgnoreMaintenance = true;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await tx.CommitAsync(ct);
    }

    private DateTime EventLogCutoff => clock.UtcNow.AddDays(-eventLogOptions.CurrentValue.RetentionDays);

    private static IReadOnlyList<BackupSection> Selected(BackupManifest manifest, IReadOnlyCollection<BackupSection> sections)
    {
        var available = manifest.Sections.Select(s => s.Name).ToHashSet();
        return BackupCatalog.WithDependencies(sections).Where(available.Contains).ToList();
    }

    private static async Task<BackupProblem?> LockoutAsync(ApplicationDbContext db, string? actorId, CancellationToken ct)
    {
        var administrators = await db.Database.SqlQueryRaw<bool>(
            """
            SELECT EXISTS (SELECT 1 FROM "AspNetUserRoles" ur
                JOIN "AspNetUsers" u ON u."Id" = ur."UserId" WHERE ur."RoleId" = @role AND NOT u."IsDeactivated") AS "Value"
            """, new NpgsqlParameter("role", BuiltInRoles.AdministratorId)).ToListAsync(ct);
        if (!administrators.Single())
        {
            return BackupProblem.NoAdministrator;
        }

        if (actorId is null)
        {
            return null;
        }

        var holds = await db.Database.SqlQueryRaw<bool>(
            """
            SELECT EXISTS (SELECT 1 FROM "AspNetUserRoles" ur WHERE ur."UserId" = @user AND ur."RoleId" = @role)
                OR EXISTS (SELECT 1 FROM "AspNetRoleClaims" c WHERE c."ClaimType" = @type AND c."ClaimValue" = @permission
                    AND (c."RoleId" = @everyone OR c."RoleId" IN (SELECT ur."RoleId" FROM "AspNetUserRoles" ur WHERE ur."UserId" = @user))) AS "Value"
            """, new NpgsqlParameter("user", actorId), new NpgsqlParameter("role", BuiltInRoles.AdministratorId),
            new NpgsqlParameter("everyone", BuiltInRoles.SignedInUsersId),
            new NpgsqlParameter("type", Permissions.ClaimType), new NpgsqlParameter("permission", Permissions.RestoreBackups)).ToListAsync(ct);
        return holds.Single() ? null : BackupProblem.OwnAccountRemoved;
    }

    private async Task<BackupResult<RestoreOutcome>> RestoreFailedAsync(string fileName, EventActor? actor, BackupProblem problem, string? message,
        CancellationToken ct)
    {
        await RecordAsync(EventTypes.System.RestoreFailed, actor, Details(fileName, (EventDetailKeys.Error, message ?? problem.ToString())), ct,
            EventLevel.Warning);
        return BackupResult<RestoreOutcome>.Fail(problem, message);
    }

    /// <summary>
    /// Marks a restore as running by taking <see cref="MaintenanceMonitor.RestoreLockKey"/> on its own connection; null if a restore already runs.
    /// Disposing the result ends the maintenance.
    /// </summary>
    internal async Task<IAsyncDisposable?> BeginMaintenanceAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var builder = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()) { Pooling = false };
        var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand($"SELECT pg_try_advisory_lock({MaintenanceMonitor.RestoreLockKey})", connection);
        if (await command.ExecuteScalarAsync(ct) is not true)
        {
            await connection.DisposeAsync();
            return null;
        }

        maintenance.Set(true);
        return new Maintenance(connection, maintenance);
    }

    private sealed class Maintenance(NpgsqlConnection connection, MaintenanceMonitor monitor) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await connection.DisposeAsync();
            monitor.Set(false);
        }
    }

    // ---- Schedule and retention ----

    public async Task<BackupSchedule> GetScheduleAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Set<BackupSchedule>().AsNoTracking().SingleAsync(ct);
    }

    public async Task<BackupResult<BackupSchedule>> SaveScheduleAsync(ClaimsPrincipal actor, BackupSchedule schedule, CancellationToken ct = default)
    {
        if (!await CanManageAsync(actor, ct))
        {
            return BackupResult<BackupSchedule>.Fail(BackupProblem.NotPermitted);
        }

        if (BackupScheduleRules.Check(schedule) is { } problem)
        {
            return BackupResult<BackupSchedule>.Fail(problem);
        }

        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var stored = await db.Set<BackupSchedule>().SingleAsync(ct);
            stored.Frequency = schedule.Frequency;
            stored.IntervalHours = schedule.IntervalHours;
            stored.Time = schedule.Time;
            stored.Weekday = schedule.Weekday;
            stored.Sections = schedule.Sections.Distinct().Order().ToList();
            stored.WithoutSecrets = schedule.WithoutSecrets;
            stored.KeepLast = schedule.KeepLast;
            stored.MaxAgeDays = schedule.MaxAgeDays;
            await db.SaveChangesAsync(ct);
        }

        await RecordAsync(EventTypes.System.BackupScheduleChanged, EventActor.From(actor), new Dictionary<string, string>
        {
            [EventDetailKeys.Schedule] = Summary(schedule),
        }, ct);
        await ApplyRetentionAsync(schedule, ct);
        return new BackupResult<BackupSchedule>(await GetScheduleAsync(ct));
    }

    /// <summary>Next scheduled backup (UTC) after now, or null when the schedule is off.</summary>
    public DateTime? NextRun(BackupSchedule schedule) => BackupScheduleRules.NextOccurrence(schedule, clock.UtcNow, clock.Zone);

    /// <summary>Invariant summary for the event log, e.g. "Daily 03:00, keep 14, delete after 30 days".</summary>
    public static string Summary(BackupSchedule s)
    {
        var when = s.Frequency switch
        {
            BackupFrequency.Off => "Off",
            BackupFrequency.Hourly => $"Every {s.IntervalHours} hours",
            BackupFrequency.Daily => $"Daily {s.Time:HH\\:mm}",
            _ => $"Weekly {s.Weekday} {s.Time:HH\\:mm}",
        };
        return s.MaxAgeDays is { } days ? $"{when}, keep {s.KeepLast}, delete after {days} days" : $"{when}, keep {s.KeepLast}";
    }

    /// <summary>Deletes scheduled backups beyond the newest <see cref="BackupSchedule.KeepLast"/> and backups older than the age limit; the newest stays.</summary>
    internal async Task<int> ApplyRetentionAsync(BackupSchedule schedule, CancellationToken ct)
    {
        var backups = await ListCoreAsync(ct);
        if (backups.Count == 0)
        {
            return 0;
        }

        var newest = backups[0].FileName;
        var delete = backups.Where(b => b.Kind == BackupKind.Scheduled).Skip(schedule.KeepLast).Select(b => b.FileName).ToHashSet();
        if (schedule.MaxAgeDays is { } days)
        {
            var cutoff = clock.UtcNow.AddDays(-days);
            delete.UnionWith(backups.Where(b => b.CreatedAt < cutoff).Select(b => b.FileName));
        }

        delete.Remove(newest);
        foreach (var name in delete)
        {
            if (PathOf(name) is { } path)
            {
                File.Delete(path);
                ManifestCache.TryRemove(path, out _);
            }
        }

        if (delete.Count > 0)
        {
            logger.LogInformation("Backup retention deleted {Count} backup(s).", delete.Count);
        }

        return delete.Count;
    }

    // ---- Helpers ----

    private async Task<bool> HasAsync(ClaimsPrincipal actor, string permission, CancellationToken ct) =>
        actor.UserId() is { Length: > 0 } id && await permissions.HasPermissionAsync(id, permission, ct);

    /// <summary>Full path of a stored backup, or null if the name is not a backup file name or the file does not exist.</summary>
    internal string? PathOf(string fileName)
    {
        if (!FileNamePattern().IsMatch(fileName))
        {
            return null;
        }

        var path = Path.Combine(Directory, fileName);
        return File.Exists(path) ? path : null;
    }

    public static BackupKind? KindOf(string fileName) =>
        FileNamePattern().Match(fileName) is { Success: true } m
            ? Enum.GetValues<BackupKind>().Cast<BackupKind?>().FirstOrDefault(k => KindName(k!.Value) == m.Groups["kind"].Value)
            : null;

    private static string KindName(BackupKind kind) => kind switch
    {
        BackupKind.OneTime => "one-time",
        BackupKind.Scheduled => "scheduled",
        BackupKind.BeforeRestore => "before-restore",
        _ => "uploaded",
    };

    [GeneratedRegex(@"^slotter-\d{8}-\d{6}(-\d+)?-(?<kind>[a-z-]+)\.zip$")]
    private static partial Regex FileNamePattern();

    private static Dictionary<string, string> Details(string fileName, params (string Key, string Value)[] more)
    {
        var details = new Dictionary<string, string> { [EventDetailKeys.Backup] = fileName };
        foreach (var (key, value) in more)
        {
            details[key] = value;
        }

        return details;
    }

    private Task RecordAsync(string type, EventActor? actor, Dictionary<string, string> details, CancellationToken ct, EventLevel level = EventLevel.Information) =>
        events.RecordAsync(new EventRecord(level, EventCategory.System, type, actor, Details: details), ct);

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException e)
        {
            logger.LogWarning(e, "Could not delete {Path}.", path);
        }
    }

    private sealed class LimitExceededException : IOException;

    /// <summary>Read-through stream that fails after <c>limit</c> bytes.</summary>
    private sealed class LimitedStream(Stream inner, long limit) : Stream
    {
        private long _read;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken));

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int Count(int read)
        {
            _read += read;
            return _read > limit ? throw new LimitExceededException() : read;
        }
    }
}

/// <summary>The <see cref="BackupModel"/> of the application's EF Core model, built once.</summary>
public sealed class BackupModelProvider(IServiceScopeFactory scopeFactory)
{
    private BackupModel? _model;

    public BackupModel Model => _model ??= Build();

    private BackupModel Build()
    {
        using var scope = scopeFactory.CreateScope();
        using var db = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext();
        return BackupModel.From(db.Model);
    }
}
