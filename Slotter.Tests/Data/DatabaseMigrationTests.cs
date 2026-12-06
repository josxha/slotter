using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.Tests.Data;

/// <summary>Startup migration against an empty database.</summary>
public sealed class DatabaseMigrationTests : IDisposable
{
    private readonly TestDatabase _database = TestDatabase.CreateEmpty();
    private readonly ServiceProvider _services;

    public DatabaseMigrationTests()
    {
        _services = TestDatabase.Services(_database.ConnectionString);
    }

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task Applies_all_migrations_to_new_database_and_seeds_the_administrator_role()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
        var role = await db.Roles.SingleAsync();
        Assert.Equal((ApplicationDbContext.AdministratorRoleId, Roles.Administrator), (role.Id, role.Name));
    }

    [Fact]
    public async Task Up_to_date_database_is_left_unchanged()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Waits_for_the_migration_lock_until_the_timeout_and_frees_it_afterwards()
    {
        await using (var holder = new NpgsqlConnection(_database.ConnectionString))
        {
            await holder.OpenAsync();
            await using var command = new NpgsqlCommand($"SELECT pg_advisory_lock({DatabaseMigrationExtensions.MigrationLockKey})", holder);
            await command.ExecuteNonQueryAsync();

            await Assert.ThrowsAsync<TimeoutException>(() => _services.MigrateDatabaseAsync(TimeSpan.FromSeconds(2)));
        }

        // The holder's session ended with its connection (pooled connections are cleared below), and the cancelled call left no lock behind.
        NpgsqlConnection.ClearAllPools();
        await _services.MigrateDatabaseAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var scope = _services.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.HasPendingModelChanges());
    }
}
