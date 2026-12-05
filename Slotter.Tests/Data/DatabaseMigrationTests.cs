using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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

    [Fact]
    public async Task Resource_materials_become_option_values()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.GetInfrastructure().GetRequiredService<IMigrator>().MigrateAsync("20261203182516_AddResources");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO AspNetRoles (Id, Name, NormalizedName) VALUES ('r1', 'Laser', 'LASER');
                INSERT INTO OpeningHoursSchedules (Id, Name, NormalizedName) VALUES (1, 'Lab', 'LAB');
                INSERT INTO Resources (Id, Name, NormalizedName, PricePerHour, Instances, SlotMinutes, DefaultScheduleId, EndRule, BookableByAll, SelfBookingEveryone, MaterialRequired)
                VALUES (1, 'Printer A', 'PRINTER A', '1.00', 1, 30, 1, 'WithinOpeningHours', 1, 0, 1),
                       (2, 'Printer B', 'PRINTER B', '1.00', 1, 30, 1, 'WithinOpeningHours', 1, 0, 0),
                       (3, 'Coffee', 'COFFEE', '0.00', 1, 30, 1, 'WithinOpeningHours', 1, 1, 0);
                INSERT INTO ResourceMaterials (ResourceId, Name, NormalizedName, PricePerHour, PriceMode)
                VALUES (1, 'PLA', 'PLA', '0.50', 'Adds'), (2, 'pla', 'PLA', '0.50', 'Adds'),
                       (1, 'Resin', 'RESIN', '3.00', 'Replaces'), (2, 'Resin', 'RESIN', '4.00', 'Replaces');
                INSERT INTO ResourceRoles (ResourceId, RoleId, Kind) VALUES (1, 'r1', 'Access'), (1, 'r1', 'SelfBooking');
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using var check = _services.CreateAsyncScope();
        var ctx = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var option = await ctx.ResourceOptions.Include(o => o.Values).SingleAsync();
        Assert.Equal("Material", option.Name);
        Assert.Equal(
            [("PLA", 0.50m, Slotter.Bookables.PriceMode.Adds), ("Resin (Printer A #1)", 3m, Slotter.Bookables.PriceMode.Replaces), ("Resin (Printer B #2)", 4m, Slotter.Bookables.PriceMode.Replaces)],
            option.Values.OrderBy(v => v.Name).Select(v => (v.Name, v.PricePerHour, v.PriceMode)));
        Assert.All(option.Values, v => Assert.True(v.UsableByAll));
        Assert.Equal([(1, true), (2, false)],
            (await ctx.ResourceOptionAssignments.OrderBy(a => a.ResourceId).ToListAsync()).Select(a => (a.ResourceId, a.Required)));
        Assert.Equal([Slotter.Bookables.ResourceRoleKind.Access], await ctx.ResourceRoles.Select(r => r.Kind).ToListAsync());
    }

    [Fact]
    public async Task Existing_resources_get_the_default_cancellation_deadline()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.GetService<IMigrator>().MigrateAsync("AddResourceGroupsAndOptions");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "OpeningHoursSchedules" ("Id", "Name", "NormalizedName") VALUES (1, 'Lab', 'LAB');
                INSERT INTO "Resources" ("Name", "NormalizedName", "PricePerHour", "Instances", "SlotMinutes", "DefaultScheduleId", "EndRule", "BookableByAll")
                VALUES ('Laser cutter', 'LASER CUTTER', 5, 1, 30, 1, 'WithinOpeningHours', 1);
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using var check = _services.CreateAsyncScope();
        var resource = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().Resources.SingleAsync();
        Assert.Equal(1440, resource.CancellationDeadlineMinutes);
    }
}
