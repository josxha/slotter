using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.Backups;

/// <param name="PreferBackup">Conflicting records take the backup's values; otherwise they stay as they are.</param>
/// <param name="DeleteMissing">Records only in the system are deleted; otherwise they stay.</param>
public sealed record SectionStrategy(bool PreferBackup = false, bool DeleteMissing = false);

public sealed record RestoreFieldChange(string Field, string? Backup, string? System);

public sealed record RestoreConflict(string Table, string Label, IReadOnlyList<RestoreFieldChange> Changes);

/// <param name="Cascaded">Records of other sections that deleting the records only in the system would delete as well.</param>
public sealed record RestoreSectionPreview(BackupSection Section, int New, int Identical, int Conflicting, int OnlyInSystem, IReadOnlyList<RestoreConflict> Conflicts,
    IReadOnlyDictionary<BackupSection, int>? Cascaded = null);

public enum RowStatus
{
    New,
    Identical,
    Conflicting,
}

/// <summary>Raised when a record cannot be restored; the restore changes nothing.</summary>
public sealed class RestoreRecordException(BackupSection section, string table, string label, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public BackupSection Section { get; } = section;
    public string Table { get; } = table;
    public string Label { get; } = label;
}

/// <summary>
/// Compares backup records with the database (<see cref="PlanAsync"/>) and applies them (<see cref="ApplyAsync"/>).
/// Records are matched by key within the same instance, otherwise through <see cref="BackupOrigin"/>, natural keys (unique indexes)
/// or equal content. A record is a row of a main table with the rows that belong to it (see <see cref="BackupTableInfo.Parents"/>).
/// </summary>
public sealed class RestoreEngine
{
    private readonly ApplicationDbContext _db;
    private readonly BackupModel _model;
    private readonly BackupManifest _manifest;
    private readonly bool _sameInstance;
    private readonly IReadOnlyList<BackupSection> _sections;
    private readonly DateTime? _eventLogCutoffUtc;

    private readonly Dictionary<string, Dictionary<string, string>> _origins = new();
    private readonly Dictionary<string, Dictionary<string, string>> _keyMap = new();
    private readonly Dictionary<string, Dictionary<string, Row>> _backupIndex = new();
    private readonly Dictionary<string, Dictionary<string, Row>> _systemIndex = new();
    private readonly Dictionary<string, HashSet<string>> _existingKeys = new();
    private readonly Dictionary<BackupSection, Dictionary<BackupSection, int>> _cascaded = new();
    private readonly List<(BackupTableInfo Table, List<Row> Backup, List<Row> System)> _tables = [];

    private RestoreEngine(ApplicationDbContext db, BackupModel model, BackupManifest manifest, Guid localInstanceId, IReadOnlyList<BackupSection> sections,
        DateTime? eventLogCutoffUtc)
    {
        _db = db;
        _model = model;
        _manifest = manifest;
        _sameInstance = manifest.InstanceId == localInstanceId;
        _sections = sections;
        _eventLogCutoffUtc = eventLogCutoffUtc;
    }

    private const string Placeholder = "\u0001new:";

    private sealed class Row(BackupTableInfo table, JsonObject data, string key)
    {
        public BackupTableInfo Table { get; } = table;
        public JsonObject Data { get; set; } = data;
        public string Key { get; set; } = key;
        public Row? Root { get; set; }
        public Row? Match { get; set; }
        public RowStatus Status { get; set; }
        public List<RestoreFieldChange> Changes { get; } = [];
        public RowStatus Final { get; set; }
        public string Label => Table.LabelColumn is { } c && Data[c] is { } v ? Text(v) ?? Key : Key;
    }

    /// <summary>Loads the records of <paramref name="sections"/> and matches them with the database.</summary>
    public static async Task<RestoreEngine> PlanAsync(ApplicationDbContext db, BackupModel model, BackupManifest manifest,
        IAsyncEnumerable<(BackupSection Section, BackupRecord Record)> records, IReadOnlyList<BackupSection> sections, DateTime? eventLogCutoffUtc,
        CancellationToken ct)
    {
        var engine = new RestoreEngine(db, model, manifest, await BackupExporter.InstanceIdAsync(db, ct), sections, eventLogCutoffUtc);
        await engine.LoadAsync(records, ct);
        await engine.LoadCascadesAsync(ct);
        return engine;
    }

    public IReadOnlyList<RestoreSectionPreview> Preview() =>
        _sections.Select(section =>
        {
            var roots = _tables.Where(t => t.Table.Section == section && t.Table.IsRoot).ToList();
            var backupRoots = roots.SelectMany(t => t.Backup).ToList();
            var conflicts = backupRoots.Where(r => r.Final == RowStatus.Conflicting)
                .Select(r => new RestoreConflict(r.Table.Name, r.Label, r.Changes.ToList()))
                .ToList();
            return new RestoreSectionPreview(section,
                backupRoots.Count(r => r.Final == RowStatus.New),
                backupRoots.Count(r => r.Final == RowStatus.Identical),
                conflicts.Count,
                roots.SelectMany(t => t.System).Count(r => r.Match is null && !IsBuiltInRole(r)),
                conflicts,
                _cascaded.GetValueOrDefault(section) ?? new Dictionary<BackupSection, int>());
        }).ToList();

    /// <summary>Writes the plan with the given strategies. Run inside the caller's transaction; throws <see cref="RestoreRecordException"/>.</summary>
    /// <param name="contentLanguage">Language of names the upgrade of older backups creates (<c>App:ContentLanguage</c>).</param>
    public async Task<IReadOnlyDictionary<BackupSection, int>> ApplyAsync(IReadOnlyDictionary<BackupSection, SectionStrategy> strategies,
        string contentLanguage, CancellationToken ct)
    {
        SectionStrategy Strategy(BackupSection s) => s == BackupSection.EventLog ? new SectionStrategy() : strategies.GetValueOrDefault(s) ?? new SectionStrategy();
        var counts = _sections.ToDictionary(s => s, _ => 0);

        // Deletes first (children before parents), so natural keys of removed rows are free for restored ones.
        foreach (var (table, _, system) in Enumerable.Reverse(_tables))
        {
            var strategy = Strategy(table.Section);
            foreach (var row in system.Where(r => r.Match is null && !IsBuiltInRole(r)))
            {
                var delete = table.IsRoot
                    ? strategy.DeleteMissing
                    : row.Root?.Match is { Final: RowStatus.Conflicting } && strategy.PreferBackup;
                if (delete)
                {
                    await RunAsync(table, row.Label, $"DELETE FROM {Q(table.Name)} AS t WHERE {KeyCondition(table)}", [Json(KeyRow(table, row.Key), "p0")], ct);
                    if (table.IsRoot)
                    {
                        counts[table.Section]++;
                    }
                }
            }
        }

        foreach (var (table, backup, _) in _tables)
        {
            var strategy = Strategy(table.Section);
            foreach (var row in backup)
            {
                var root = row.Root ?? row;
                var write = root.Final == RowStatus.New || (root.Final == RowStatus.Conflicting && strategy.PreferBackup);
                if (!write || row.Status == RowStatus.Identical)
                {
                    continue;
                }

                var data = Remap(row, final: true);
                if (row.Status == RowStatus.New)
                {
                    await InsertAsync(table, row, data, ct);
                }
                else
                {
                    var columns = data.Select(p => p.Key).Where(c => table.Columns.Contains(c) && !table.PrimaryKey.Contains(c)).ToList();
                    if (columns.Count > 0)
                    {
                        var sql = $"UPDATE {Q(table.Name)} AS t SET ({string.Join(", ", columns.Select(Q))}) = " +
                                  $"(SELECT {string.Join(", ", columns.Select(c => "r." + Q(c)))} FROM json_populate_record(null::{Q(table.Name)}, @p0::json) AS r) " +
                                  $"WHERE {KeyCondition(table, "@p1")}";
                        await RunAsync(table, row.Label, sql, [Json(data, "p0"), Json(KeyRow(table, row.Match!.Key), "p1")], ct);
                    }

                    _keyMap[table.Name][row.Key] = row.Match!.Key;
                }

                if (row.Root is null)
                {
                    counts[table.Section]++;
                }
            }
        }

        // Resources and groups of backups older than format 10 get group defaults and overrides.
        await Bookables.ResourceSettingsUpgrade.RunAsync(_db, contentLanguage, ct);
        // A merge can put backup members into live sets and the reverse; counts and groups are kept by ResourceService only.
        await Bookables.ResourceService.SyncSetsAsync(_db, ct);
        return counts;
    }

    private async Task InsertAsync(BackupTableInfo table, Row row, JsonObject data, CancellationToken ct)
    {
        var keepKey = !table.GeneratedKey || _sameInstance;
        var columns = data.Select(p => p.Key).Where(c => table.Columns.Contains(c) && (keepKey || !table.PrimaryKey.Contains(c))).ToList();
        var key = string.Join(", ", table.PrimaryKey.Select(Q));
        var sql = $"INSERT INTO {Q(table.Name)} ({string.Join(", ", columns.Select(Q))}) " +
                  $"SELECT {string.Join(", ", columns.Select(c => "r." + Q(c)))} FROM json_populate_record(null::{Q(table.Name)}, @p0::json) AS r " +
                  $"RETURNING json_build_array({key})::text AS \"Value\"";
        List<string> result;
        try
        {
            result = await _db.Database.SqlQueryRaw<string>(sql, Json(data, "p0")).ToListAsync(ct);
        }
        catch (PostgresException e)
        {
            throw Failure(table, row.Label, e);
        }

        var localKey = result.Single();
        _keyMap[table.Name][row.Key] = localKey;
        if (!_sameInstance)
        {
            await RecordOriginAsync(table, row.Key, localKey, ct);
        }
    }

    /// <summary>Remembers the local key of records matched or created from another instance.</summary>
    public async Task SaveOriginsAsync(CancellationToken ct)
    {
        if (_sameInstance)
        {
            return;
        }

        foreach (var (table, backup, _) in _tables.Where(t => t.Table.GeneratedKey))
        {
            foreach (var row in backup.Where(r => r.Match is not null))
            {
                await RecordOriginAsync(table, row.Key, row.Match!.Key, ct);
            }
        }
    }

    private Task RecordOriginAsync(BackupTableInfo table, string sourceKey, string localKey, CancellationToken ct) =>
        !table.GeneratedKey
            ? Task.CompletedTask
            : _db.Database.ExecuteSqlRawAsync(
                "INSERT INTO \"BackupOrigins\" (\"SourceInstanceId\", \"Table\", \"SourceKey\", \"LocalKey\") VALUES (@p0, @p1, @p2, @p3) " +
                "ON CONFLICT (\"SourceInstanceId\", \"Table\", \"SourceKey\") DO UPDATE SET \"LocalKey\" = excluded.\"LocalKey\"",
                [new NpgsqlParameter("p0", _manifest.InstanceId), new NpgsqlParameter("p1", table.Name), new NpgsqlParameter("p2", sourceKey),
                    new NpgsqlParameter("p3", localKey)], ct);

    private async Task RunAsync(BackupTableInfo table, string label, string sql, NpgsqlParameter[] parameters, CancellationToken ct)
    {
        try
        {
            await _db.Database.ExecuteSqlRawAsync(sql, parameters, ct);
        }
        catch (PostgresException e)
        {
            throw Failure(table, label, e);
        }
    }

    private static RestoreRecordException Failure(BackupTableInfo table, string label, PostgresException e) =>
        new(table.Section, table.Name, label, $"{table.Section}: {table.Name} \"{label}\" cannot be restored: {e.MessageText}", e);

    private async Task LoadAsync(IAsyncEnumerable<(BackupSection Section, BackupRecord Record)> records, CancellationToken ct)
    {
        var bySection = new Dictionary<(BackupSection, string), List<JsonObject>>();
        await foreach (var (section, record) in records.WithCancellation(ct))
        {
            if (!_sections.Contains(section))
            {
                continue;
            }

            if (!bySection.TryGetValue((section, record.Table), out var list))
            {
                bySection[(section, record.Table)] = list = [];
            }

            list.Add(record.Row);
        }

        if (!_sameInstance)
        {
            foreach (var origin in await _db.Set<BackupOrigin>().AsNoTracking().Where(o => o.SourceInstanceId == _manifest.InstanceId).ToListAsync(ct))
            {
                Map(_origins, origin.Table)[origin.SourceKey] = origin.LocalKey;
            }
        }

        await LoadExistingKeysAsync(ct);
        foreach (var table in _model.Of(_sections))
        {
            var system = new List<Row>();
            await foreach (var data in BackupExporter.RowsAsync(_db, table, ct).WithCancellation(ct))
            {
                var row = new Row(table, data, KeyOf(data, table.PrimaryKey)!);
                row.Root = table.IsRoot ? null : ParentOf(table, data, _systemIndex)?.Let(p => p.Root ?? p);
                system.Add(row);
                Map(_systemIndex, table.Name)[row.Key] = row;
            }

            var backup = new List<Row>();
            foreach (var data in bySection.GetValueOrDefault((table.Section, table.Name)) ?? [])
            {
                if (table.Section == BackupSection.EventLog && _eventLogCutoffUtc is { } cutoff
                    && data["OccurredAt"]?.GetValue<string>() is { } at && DateTime.Parse(at, System.Globalization.CultureInfo.InvariantCulture) < cutoff)
                {
                    continue;
                }

                if (!AdjustBuiltInRoles(table.Name, data))
                {
                    continue;
                }

                var row = new Row(table, data, KeyOf(data, table.PrimaryKey)
                                               ?? throw new BackupFormatException(BackupProblem.Damaged, "The backup file is damaged."));
                row.Root = table.IsRoot ? null : ParentOf(table, data, _backupIndex)?.Let(p => p.Root ?? p);
                Map(_backupIndex, table.Name)[row.Key] = row;
                backup.Add(row);
            }

            if (table.ForeignKeys.FirstOrDefault(fk => fk.PrincipalTable == table.Name) is { } self)
            {
                backup = ParentsFirst(backup, self);
            }

            Match(table, backup, system);
            _tables.Add((table, backup, system));
        }

        // A record conflicts if its main row or any row belonging to it differs.
        foreach (var (table, backup, system) in _tables)
        {
            foreach (var row in backup)
            {
                row.Final = row.Status;
                if (row.Root is { } root && row.Status != RowStatus.Identical && root.Final == RowStatus.Identical)
                {
                    root.Final = RowStatus.Conflicting;
                }

                if (row.Root is { } r && row.Status != RowStatus.Identical && r.Final != RowStatus.New)
                {
                    AddChildChange(r, table.Name, backup: 1, system: 0);
                }
            }

            foreach (var row in system.Where(r => r.Match is null && !table.IsRoot))
            {
                if (row.Root?.Match is { } backupRoot && backupRoot.Final != RowStatus.New)
                {
                    if (backupRoot.Final == RowStatus.Identical)
                    {
                        backupRoot.Final = RowStatus.Conflicting;
                    }

                    AddChildChange(backupRoot, table.Name, backup: 0, system: 1);
                }
            }
        }
    }

    /// <summary>
    /// Keeps the built-in roles intact for backups taken before a built-in role existed: a backup role with the name of a
    /// built-in role is renamed like the migration does, and stored members of a role with implicit members are dropped.
    /// Returns false for a row that is not restored.
    /// </summary>
    private static bool AdjustBuiltInRoles(string table, JsonObject data)
    {
        if (table == "AspNetUserRoles")
        {
            return !(Text(data["RoleId"]) is { } roleId && BuiltInRoles.HasImplicitMembers(roleId));
        }

        if (table == "AspNetRoles" && Text(data["Id"]) is { } id && !BuiltInRoles.IsBuiltIn(id)
            && BuiltInRoles.All.FirstOrDefault(r => r.NormalizedName == Text(data["NormalizedName"])) is { } builtIn)
        {
            data["Name"] = builtIn.Name + BuiltInRoles.RenamedSuffix;
            data["NormalizedName"] = (builtIn.Name + BuiltInRoles.RenamedSuffix).ToUpperInvariant();
        }

        return true;
    }

    /// <summary>System rows of built-in roles are never deleted, even if a backup lacks them.</summary>
    private static bool IsBuiltInRole(Row row) =>
        row.Table.Name == "AspNetRoles" && Text(row.Data["Id"]) is { } id && BuiltInRoles.IsBuiltIn(id);

    /// <summary>Orders rows of a table that refers to itself so that a referenced row is inserted before the rows that refer to it.</summary>
    private static List<Row> ParentsFirst(List<Row> rows, BackupForeignKey self)
    {
        var keys = rows.Select(r => r.Key).ToHashSet();
        var placed = new HashSet<string>();
        var result = new List<Row>();
        var remaining = rows.ToList();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(r => KeyOf(r.Data, self.Columns) is not { } parent || !keys.Contains(parent) || placed.Contains(parent)).ToList();
            if (ready.Count == 0)
            {
                ready = remaining;
            }

            foreach (var row in ready)
            {
                placed.Add(row.Key);
                remaining.Remove(row);
            }

            result.AddRange(ready);
        }

        return result;
    }

    private static void AddChildChange(Row root, string table, int backup, int system)
    {
        var index = root.Changes.FindIndex(c => c.Field == table);
        var (b, s) = index < 0 ? (0, 0) : (int.Parse(root.Changes[index].Backup!), int.Parse(root.Changes[index].System!));
        var change = new RestoreFieldChange(table, (b + backup).ToString(), (s + system).ToString());
        if (index < 0)
        {
            root.Changes.Add(change);
        }
        else
        {
            root.Changes[index] = change;
        }
    }

    private void Match(BackupTableInfo table, List<Row> backup, List<Row> system)
    {
        var unmatched = system.ToDictionary(r => r.Key);
        var byUnique = table.UniqueKeys.Select(columns => (columns, index: system
                .Select(r => (key: KeyOf(r.Data, columns), r))
                .Where(x => x.key is not null)
                .GroupBy(x => x.key!)
                .ToDictionary(g => g.Key, g => g.First().r)))
            .ToList();
        var byContent = system.GroupBy(r => Content(table, r.Data)).ToDictionary(g => g.Key, g => g.ToList());
        var map = Map(_keyMap, table.Name);

        foreach (var row in backup)
        {
            var data = Remap(row, final: false);
            Row? match = null;
            if (CandidateKey(table, row.Key, data) is { } candidate && unmatched.TryGetValue(candidate, out var byKey))
            {
                match = byKey;
            }

            foreach (var (columns, index) in byUnique)
            {
                if (match is null && KeyOf(data, columns) is { } unique && index.TryGetValue(unique, out var u) && unmatched.ContainsKey(u.Key))
                {
                    match = u;
                }
            }

            var systemRoot = row.Root?.Match;
            if (match is null && byContent.TryGetValue(Content(table, data), out var same))
            {
                match = same.FirstOrDefault(s => unmatched.ContainsKey(s.Key) && (table.IsRoot || (systemRoot is not null && s.Root == systemRoot)));
            }

            if (match is not null && !table.IsRoot && match.Root != systemRoot)
            {
                // A row that belongs to another record is not this one.
                match = null;
            }

            if (match is null)
            {
                row.Status = RowStatus.New;
                map[row.Key] = Placeholder + table.Name + ":" + row.Key;
                continue;
            }

            unmatched.Remove(match.Key);
            row.Match = match;
            match.Match = row;
            map[row.Key] = match.Key;
            foreach (var column in Compared(table, data))
            {
                var mine = data[column];
                var theirs = match.Data[column];
                if (!JsonNode.DeepEquals(mine, theirs))
                {
                    row.Changes.Add(new RestoreFieldChange(column, Text(mine), Text(theirs)));
                }
            }

            row.Status = row.Changes.Count == 0 ? RowStatus.Identical : RowStatus.Conflicting;
        }
    }

    /// <summary>Local key a backup row would have without a natural key match: the same key within the instance, otherwise its origin.</summary>
    private string? CandidateKey(BackupTableInfo table, string sourceKey, JsonObject remapped)
    {
        if (table.GeneratedKey && !_sameInstance)
        {
            return _origins.GetValueOrDefault(table.Name)?.GetValueOrDefault(sourceKey);
        }

        return KeyOf(remapped, table.PrimaryKey);
    }

    /// <summary>The row with references to the local keys; references to records that are new hold a placeholder until they are inserted.</summary>
    private JsonObject Remap(Row row, bool final)
    {
        var data = row.Data.DeepClone().AsObject();
        foreach (var fk in row.Table.ForeignKeys)
        {
            if (KeyOf(row.Data, fk.Columns) is not { } source)
            {
                continue;
            }

            var local = ResolveReference(fk, source);
            // When writing, a placeholder left means the referenced new row was not inserted (e.g. its record kept the system's values).
            if (local is null || (final && local.StartsWith(Placeholder, StringComparison.Ordinal)))
            {
                if (!fk.Nullable)
                {
                    throw new RestoreRecordException(row.Table.Section, row.Table.Name, row.Label,
                        $"{row.Table.Section}: {row.Table.Name} \"{row.Label}\" cannot be restored: it refers to a missing {fk.PrincipalTable} record.");
                }

                foreach (var column in fk.Columns)
                {
                    data[column] = null;
                }

                continue;
            }

            if (local.StartsWith(Placeholder, StringComparison.Ordinal))
            {
                foreach (var column in fk.Columns)
                {
                    data[column] = JsonValue.Create(local);
                }

                continue;
            }

            var values = JsonNode.Parse(local)!.AsArray();
            for (var i = 0; i < fk.Columns.Count; i++)
            {
                data[fk.Columns[i]] = values[i]?.DeepClone();
            }
        }

        return data;
    }

    private string? ResolveReference(BackupForeignKey fk, string source)
    {
        if (_keyMap.TryGetValue(fk.PrincipalTable, out var map) && map.TryGetValue(source, out var mapped))
        {
            return mapped;
        }

        var principal = _model.Find(fk.PrincipalTable);
        var candidate = principal is { GeneratedKey: true } && !_sameInstance
            ? _origins.GetValueOrDefault(fk.PrincipalTable)?.GetValueOrDefault(source)
            : source;
        return candidate is not null && ExistingKeys(fk.PrincipalTable).Contains(candidate) ? candidate : null;
    }

    private HashSet<string> ExistingKeys(string table) => _existingKeys.GetValueOrDefault(table) ?? [];

    /// <summary>Loads the keys of every table that the restored tables refer to.</summary>
    private async Task LoadExistingKeysAsync(CancellationToken ct)
    {
        foreach (var table in _model.Of(_sections).SelectMany(t => t.ForeignKeys).Select(fk => fk.PrincipalTable).Distinct())
        {
            var info = _model.Find(table);
            var key = info is null ? "\"Id\"" : string.Join(", ", info.PrimaryKey.Select(Q));
            var sql = $"SELECT json_build_array({key})::text AS \"Value\" FROM {Q(table)}";
            _existingKeys[table] = (await _db.Database.SqlQueryRaw<string>(sql).ToListAsync(ct)).Select(NormalizeKey).ToHashSet();
        }
    }

    /// <summary>
    /// Per section, counts the records of other sections that the database deletes along with the section's records that are only in
    /// the system (cascading references), so the confirmation can name them.
    /// </summary>
    private async Task LoadCascadesAsync(CancellationToken ct)
    {
        var links = new Dictionary<(string Table, BackupForeignKey Fk), List<KeyLink>>();
        foreach (var section in _sections.Where(s => s != BackupSection.EventLog))
        {
            var deleted = new Dictionary<string, HashSet<string>>();
            foreach (var (table, _, system) in _tables.Where(t => t.Table.Section == section && t.Table.IsRoot))
            {
                Set(deleted, table.Name).UnionWith(system.Where(r => r.Match is null).Select(r => r.Key));
            }

            if (deleted.Values.All(d => d.Count == 0))
            {
                continue;
            }

            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var table in _model.Ordered.DistinctBy(t => t.Name))
                {
                    foreach (var fk in table.ForeignKeys.Where(fk => fk.Cascade && deleted.GetValueOrDefault(fk.PrincipalTable) is { Count: > 0 }))
                    {
                        if (!links.TryGetValue((table.Name, fk), out var list))
                        {
                            var sql = $"SELECT json_build_array({string.Join(", ", table.PrimaryKey.Select(Q))})::text AS \"Key\", " +
                                      $"json_build_array({string.Join(", ", fk.Columns.Select(Q))})::text AS \"Parent\" FROM {Q(table.Name)} " +
                                      $"WHERE {string.Join(" AND ", fk.Columns.Select(c => Q(c) + " IS NOT NULL"))}";
                            list = links[(table.Name, fk)] = await _db.Database.SqlQueryRaw<KeyLink>(sql).ToListAsync(ct);
                        }

                        var principal = deleted[fk.PrincipalTable];
                        var target = Set(deleted, table.Name);
                        foreach (var link in list.Where(l => principal.Contains(NormalizeKey(l.Parent))))
                        {
                            changed |= target.Add(NormalizeKey(link.Key));
                        }
                    }
                }
            }

            var counts = _model.Ordered
                .Where(t => t.IsRoot && t.Section != section && t.Section != BackupSection.EventLog && deleted.GetValueOrDefault(t.Name) is { Count: > 0 })
                .GroupBy(t => t.Section)
                .ToDictionary(g => g.Key, g => g.Sum(t => deleted[t.Name].Count));
            if (counts.Count > 0)
            {
                _cascaded[section] = counts;
            }
        }
    }

    private static HashSet<string> Set(Dictionary<string, HashSet<string>> sets, string table) =>
        sets.TryGetValue(table, out var set) ? set : sets[table] = [];

    /// <summary>Keys as <see cref="KeyOf"/> writes them (PostgreSQL puts a space after commas).</summary>
    private static string NormalizeKey(string key) => JsonNode.Parse(key)!.ToJsonString();

    private sealed class KeyLink
    {
        public string Key { get; set; } = "";
        public string Parent { get; set; } = "";
    }

    private Row? ParentOf(BackupTableInfo table, JsonObject data, Dictionary<string, Dictionary<string, Row>> index)
    {
        foreach (var fk in table.Parents)
        {
            if (KeyOf(data, fk.Columns) is { } key && index.GetValueOrDefault(fk.PrincipalTable)?.GetValueOrDefault(key) is { } parent)
            {
                return parent;
            }
        }

        return null;
    }

    private static IEnumerable<string> Compared(BackupTableInfo table, JsonObject data) =>
        data.Select(p => p.Key)
            .Where(c => table.Columns.Contains(c) && !BackupCatalog.VolatileColumns.Contains(c) && !(table.GeneratedKey && table.PrimaryKey.Contains(c)))
            .Order(StringComparer.Ordinal);

    private static string Content(BackupTableInfo table, JsonObject data)
    {
        var content = new JsonObject();
        foreach (var column in Compared(table, data).Where(c => !BackupCatalog.SecretColumns.Contains(c)))
        {
            content[column] = data[column]?.DeepClone();
        }

        return content.ToJsonString();
    }

    private static string? KeyOf(JsonObject data, IReadOnlyList<string> columns)
    {
        var values = new JsonArray();
        foreach (var column in columns)
        {
            if (data[column] is not { } value)
            {
                return null;
            }

            if (value is JsonValue v && v.TryGetValue<string>(out var s) && s.StartsWith(Placeholder, StringComparison.Ordinal))
            {
                return columns.Count == 1 ? s : null;
            }

            values.Add(value.DeepClone());
        }

        return values.ToJsonString();
    }

    private static JsonObject KeyRow(BackupTableInfo table, string key)
    {
        var values = JsonNode.Parse(key)!.AsArray();
        var row = new JsonObject();
        for (var i = 0; i < table.PrimaryKey.Count; i++)
        {
            row[table.PrimaryKey[i]] = values[i]?.DeepClone();
        }

        return row;
    }

    private static string KeyCondition(BackupTableInfo table, string parameter = "@p0") =>
        $"({string.Join(", ", table.PrimaryKey.Select(c => "t." + Q(c)))}) = " +
        $"(SELECT {string.Join(", ", table.PrimaryKey.Select(c => "k." + Q(c)))} FROM json_populate_record(null::{Q(table.Name)}, {parameter}::json) AS k)";

    private static NpgsqlParameter Json(JsonObject data, string name) => new(name, data.ToJsonString());

    private static string? Text(JsonNode? node) => node switch
    {
        null => null,
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => node.ToJsonString(),
    };

    private static string Q(string identifier) => BackupExporter.Quote(identifier);

    private static Dictionary<string, T> Map<T>(Dictionary<string, Dictionary<string, T>> maps, string table)
    {
        if (!maps.TryGetValue(table, out var map))
        {
            maps[table] = map = new Dictionary<string, T>();
        }

        return map;
    }
}

internal static class LetExtension
{
    public static TResult Let<T, TResult>(this T value, Func<T, TResult> f) => f(value);
}
