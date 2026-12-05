using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Slotter.Data;

namespace Slotter.Tests.Data;

/// <summary>
/// Migrations run completely inside their transactions (no SQLite table rebuilds) and produce the schema of the model.
/// </summary>
public sealed class MigrationSafetyTests : IDisposable
{
    private readonly string _migrated = Path.Combine(Path.GetTempPath(), $"slotter-test-{Guid.NewGuid():N}.db");
    private readonly string _created = Path.Combine(Path.GetTempPath(), $"slotter-test-{Guid.NewGuid():N}.db");
    private readonly List<(LogLevel Level, EventId Id, string Message)> _logs = [];

    public void Dispose()
    {
        File.Delete(_migrated);
        File.Delete(_created);
    }

    private ServiceProvider Services(string file)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(new ListLoggerProvider(_logs)).SetMinimumLevel(LogLevel.Information));
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite($"DataSource={file};Pooling=false"));
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Migrations_log_no_warnings()
    {
        await using var services = Services(_migrated);

        await services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        Assert.Empty(_logs.Where(l => l.Level >= LogLevel.Warning).Select(l => $"{l.Id.Name}: {l.Message}"));
    }

    [Fact]
    public async Task Migrated_schema_matches_the_model()
    {
        await using (var services = Services(_migrated))
        {
            await services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
        }

        await using (var services = Services(_created))
        await using (var scope = services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        }

        var model = await SchemaAsync(_created);
        var migrated = await SchemaAsync(_migrated);
        Assert.Empty(model.Except(migrated));
        Assert.Empty(migrated.Except(model));
    }

    /// <summary>
    /// Columns whose default differs between a migrated database and the model. <c>AddColumn(defaultValue: ...)</c>
    /// adds a default that SQLite cannot drop without a table rebuild. EF writes every column on insert, so the default
    /// is never used.
    /// </summary>
    private static readonly HashSet<string> MigrationOnlyDefaults = ["AspNetUsers.IsDeactivated", "AspNetUsers.LoginMethod"];

    /// <summary>Columns, foreign keys and indexes of all application tables, independent of column order.</summary>
    private static async Task<List<string>> SchemaAsync(string file)
    {
        await using var connection = new SqliteConnection($"DataSource={file};Pooling=false");
        await connection.OpenAsync();
        var schema = new List<string>();
        var tables = await QueryAsync(connection,
            "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EF%'",
            r => r.GetString(0));

        foreach (var table in tables)
        {
            schema.AddRange(await QueryAsync(connection, $"SELECT name, type, \"notnull\", pk, dflt_value FROM pragma_table_info('{table}')",
                r => $"{table} column {r.GetString(0)} {r.GetString(1)} notnull={r.GetInt32(2)} pk={r.GetInt32(3)} default={Default(table, r)}"));
            schema.AddRange(await QueryAsync(connection, $"SELECT id, seq, \"from\", \"table\", \"to\", on_update, on_delete FROM pragma_foreign_key_list('{table}')",
                r => $"{table} fk {r.GetInt32(1)} {r.GetString(2)} -> {r.GetString(3)}.{r.GetString(4)} update={r.GetString(5)} delete={r.GetString(6)}"));
            schema.AddRange(await QueryAsync(connection,
                $"SELECT l.name, l.\"unique\", (SELECT group_concat(name) FROM (SELECT name FROM pragma_index_info(l.name) ORDER BY seqno)) " +
                $"FROM pragma_index_list('{table}') l WHERE l.origin = 'c'",
                r => $"{table} index {r.GetString(0)} unique={r.GetInt32(1)} ({r.GetString(2)})"));
        }

        schema.Sort(StringComparer.Ordinal);
        return schema;
    }

    private static string Default(string table, SqliteDataReader column) =>
        column.IsDBNull(4) || MigrationOnlyDefaults.Contains($"{table}.{column.GetString(0)}") ? "" : column.GetString(4);

    private static async Task<List<T>> QueryAsync<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> map)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        var result = new List<T>();
        while (await reader.ReadAsync())
        {
            result.Add(map(reader));
        }

        return result;
    }

    private sealed class ListLoggerProvider(List<(LogLevel, EventId, string)> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ListLogger(logs);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<(LogLevel, EventId, string)> logs) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (logs)
                {
                    logs.Add((logLevel, eventId, formatter(state, exception)));
                }
            }
        }
    }
}
