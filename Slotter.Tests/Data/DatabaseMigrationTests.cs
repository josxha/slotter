using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;

namespace Slotter.Tests.Data;

/// <summary>Startup migration against a temporary database file.</summary>
public sealed class DatabaseMigrationTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"slotter-test-{Guid.NewGuid():N}.db");
    private readonly ServiceProvider _services;

    public DatabaseMigrationTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(ConnectionString));
        _services = services.BuildServiceProvider();
    }

    private string ConnectionString => $"DataSource={_file};Pooling=false";

    public void Dispose()
    {
        _services.Dispose();
        File.Delete(_file);
    }

    [Fact]
    public async Task Applies_all_migrations_to_new_database()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task Up_to_date_database_is_left_unchanged()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Abandoned_migration_lock_fails_with_timeout()
    {
        await using (var connection = new SqliteConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE "__EFMigrationsLock" ("Id" INTEGER NOT NULL PRIMARY KEY, "Timestamp" TEXT NOT NULL);
                INSERT INTO "__EFMigrationsLock" ("Id", "Timestamp") VALUES (1, '2026-01-01 00:00:00+00:00');
                """;
            await command.ExecuteNonQueryAsync();
        }

        var ex = await Assert.ThrowsAsync<TimeoutException>(() => _services.MigrateDatabaseAsync(TimeSpan.FromSeconds(2)));
        Assert.Contains("__EFMigrationsLock", ex.Message);
    }
}
