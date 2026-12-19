using System.Data;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Backups;

/// <summary>Reads the rows of backup sections from the database.</summary>
public static class BackupExporter
{
    /// <summary>
    /// Writes a backup of <paramref name="sections"/> (dependencies already added) to <paramref name="output"/> from one read-only snapshot,
    /// so writes that commit meanwhile are either fully included or not at all. Does not take the write lock.
    /// </summary>
    public static async Task<BackupManifest> WriteAsync(ApplicationDbContext db, BackupModel model, Stream output, IReadOnlyList<BackupSection> sections,
        bool withoutSecrets, BackupKind kind, DateTime createdAtUtc, CancellationToken ct)
    {
        db.SkipWriteLock = true;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        var instanceId = await InstanceIdAsync(db, ct);
        BackupManifest? manifest = null;
        await BackupFormat.WriteAsync(output, section => RecordsAsync(db, model, section, withoutSecrets, ct), sections,
            infos => manifest = new BackupManifest(BackupFormat.CurrentVersion, SlotterVersion, instanceId, createdAtUtc, kind, withoutSecrets, infos), ct);
        await tx.CommitAsync(ct);
        return manifest!;
    }

    public static string SlotterVersion { get; } =
        typeof(BackupExporter).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public static async Task<Guid> InstanceIdAsync(ApplicationDbContext db, CancellationToken ct) =>
        (await db.Database.SqlQueryRaw<Guid>("SELECT \"InstanceId\" AS \"Value\" FROM \"InstanceSettings\" WHERE \"Id\" = 1").ToListAsync(ct)).Single();

    /// <summary>Rows of one table of a section as JSON objects with one property per column.</summary>
    public static IAsyncEnumerable<JsonObject> RowsAsync(ApplicationDbContext db, BackupTableInfo table, CancellationToken ct) =>
        db.Database.SqlQueryRaw<string>(SelectSql(table)).AsAsyncEnumerable().Select(json => JsonNode.Parse(json)!.AsObject());

    public static string SelectSql(BackupTableInfo table)
    {
        var where = table.Definition.Filter is { } filter ? $" WHERE {filter}" : "";
        var order = string.Join(", ", table.PrimaryKey.Select(c => $"t.{Quote(c)}"));
        return $"SELECT row_to_json(t)::text AS \"Value\" FROM {Quote(table.Name)} AS t{where} ORDER BY {order}";
    }

    public static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static async IAsyncEnumerable<BackupRecord> RecordsAsync(ApplicationDbContext db, BackupModel model, BackupSection section, bool withoutSecrets,
        [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var table in model.Of([section]))
        {
            if (withoutSecrets && table.Definition.Secret)
            {
                continue;
            }

            await foreach (var row in RowsAsync(db, table, ct).WithCancellation(ct))
            {
                if (withoutSecrets)
                {
                    foreach (var column in BackupCatalog.SecretColumns)
                    {
                        row.Remove(column);
                    }
                }

                yield return new BackupRecord(table.Name, row);
            }
        }
    }
}
