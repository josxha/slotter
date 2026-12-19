using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Slotter.Backups;
using Slotter.Bookables;

namespace Slotter.AcceptanceTests.Support;

/// <summary>Arranges and reads backups through <see cref="BackupService"/> for the backup steps (service and UI).</summary>
public sealed class BackupData(SlotterDriver driver) : IAsyncDisposable
{
    private NpgsqlConnection? _restoreLock;

    /// <summary>The backup the scenario is about.</summary>
    public BackupInfo? Backup { get; set; }

    public Task<T> WithAsync<T>(Func<BackupService, Task<T>> action) => driver.WithAsync(action);

    public async Task<BackupInfo> CreateAsync(IReadOnlyCollection<BackupSection>? sections = null, bool withoutSecrets = false,
        ClaimsPrincipal? actor = null)
    {
        actor ??= await driver.AdministratorAsync();
        var result = await WithAsync(s => s.CreateAsync(actor, sections ?? Enum.GetValues<BackupSection>(), withoutSecrets));
        Assert.True(result.Succeeded, $"Backup failed: {result.Problem} {result.Message}");
        return Backup = result.Value!;
    }

    public async Task<IReadOnlyList<BackupInfo>> ListAsync()
    {
        var admin = await driver.AdministratorAsync();
        return (await WithAsync(s => s.ListAsync(admin))).Value!;
    }

    public async Task<BackupResult<RestoreOutcome>> RestoreAsync(IReadOnlyList<BackupSection> sections, bool preferBackup = false, bool delete = false,
        ClaimsPrincipal? actor = null, BackupInfo? backup = null)
    {
        actor ??= await driver.AdministratorAsync();
        var request = new RestoreRequest(sections, sections.ToDictionary(s => s, _ => new SectionStrategy(preferBackup, delete)));
        var name = (backup ?? Backup)!.FileName;
        return await WithAsync(s => s.RestoreAsync(actor, name, request));
    }

    public async Task<RestorePreview> PreviewAsync(IReadOnlyList<BackupSection> sections)
    {
        var admin = await driver.AdministratorAsync();
        var result = await WithAsync(s => s.PreviewAsync(admin, Backup!.FileName, sections));
        Assert.True(result.Succeeded, $"Preview failed: {result.Problem} {result.Message}");
        return result.Value!;
    }

    /// <summary>Full path of the backup's file.</summary>
    public string PathOf(BackupInfo backup) => Path.Combine(driver.Server.Services.GetRequiredService<BackupService>().Directory, backup.FileName);

    /// <summary>Rewrites the backup file, changing the text of its entries with <paramref name="change"/> (entry name, text).</summary>
    public async Task RewriteAsync(Func<string, string, string> change)
    {
        var path = PathOf(Backup!);
        var copy = new MemoryStream();
        await using (var source = await ZipArchive.CreateAsync(File.OpenRead(path), ZipArchiveMode.Read, false, null))
        await using (var target = await ZipArchive.CreateAsync(copy, ZipArchiveMode.Create, true, null))
        {
            foreach (var entry in source.Entries)
            {
                using var reader = new StreamReader(await entry.OpenAsync());
                var text = await reader.ReadToEndAsync();
                await using var writer = new StreamWriter(await target.CreateEntry(entry.FullName).OpenAsync(), new UTF8Encoding(false));
                await writer.WriteAsync(change(entry.FullName, text));
            }
        }

        await File.WriteAllBytesAsync(path, copy.ToArray());
    }

    /// <summary>Gives the backup a newer format version than this Slotter supports.</summary>
    public Task MakeNewerAsync() => RewriteAsync((name, text) =>
    {
        if (name != BackupFormat.ManifestEntry)
        {
            return text;
        }

        var manifest = JsonNode.Parse(text)!;
        manifest["formatVersion"] = BackupFormat.CurrentVersion + 1;
        return manifest.ToJsonString();
    });

    /// <summary>Makes the backup look like one of another installation.</summary>
    public async Task FromOtherInstanceAsync()
    {
        await using var db = await driver.DbAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE \"InstanceSettings\" SET \"InstanceId\" = {0}", [Guid.NewGuid()]);
    }

    /// <summary>Holds the restore lock, as a restore in this or another instance does, until the scenario ends.</summary>
    public async Task HoldRestoreLockAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(driver.Server.ConnectionString) { Pooling = false };
        _restoreLock = new NpgsqlConnection(builder.ConnectionString);
        await _restoreLock.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT pg_advisory_lock({MaintenanceMonitor.RestoreLockKey})", _restoreLock);
        await command.ExecuteScalarAsync();
    }

    /// <summary>Counts of the data a restore could change, to check that nothing changed.</summary>
    public async Task<string> SnapshotAsync()
    {
        await using var db = await driver.DbAsync();
        var resources = await db.Set<Resource>().OrderBy(r => r.Id).Select(r => $"{r.Id}:{r.Name}:{r.Instances}").ToListAsync();
        return $"users {await db.Users.CountAsync()}, roles {await db.Roles.CountAsync()}, bookings {await db.Bookings.CountAsync()}, " +
               $"blocked {await db.BlockedTimes.CountAsync()}, resources {string.Join(",", resources)}";
    }

    public async Task<int> InstancesAsync(string resource)
    {
        await using var db = await driver.DbAsync();
        return await db.Set<Resource>().Where(r => r.Name == resource).Select(r => r.Instances).SingleAsync();
    }

    public async Task SetInstancesAsync(string resource, int instances)
    {
        await using var db = await driver.DbAsync();
        await db.Set<Resource>().Where(r => r.Name == resource).ExecuteUpdateAsync(u => u.SetProperty(r => r.Instances, instances));
    }

    /// <summary>"Laser cutter" with 2 instances in the backup and 3 in the system.</summary>
    public async Task InstancesDifferAsync()
    {
        await driver.CreateResourceAsync("Laser cutter", configure: r => r.Instances = 2);
        await CreateAsync([BackupSection.Resources]);
        await SetInstancesAsync("Laser cutter", 3);
    }

    public async ValueTask DisposeAsync()
    {
        if (_restoreLock is not null)
        {
            await _restoreLock.DisposeAsync();
        }
    }

    /// <summary>A section as specs name it, e.g. "blocked times".</summary>
    public static BackupSection Section(string name) =>
        Enum.Parse<BackupSection>(name.Replace(" ", ""), ignoreCase: true);

    /// <summary>Sections as specs list them, e.g. "resources and roles" or "bookings, users, resources and roles".</summary>
    public static List<BackupSection> Sections(string list) =>
        list.Split([", ", " and "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Section).ToList();
}
