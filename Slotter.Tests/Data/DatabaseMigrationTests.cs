using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
    public async Task Lists_accounts_with_the_same_email_and_migrates_only_after_they_are_fixed()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            var before = migrations[migrations.IndexOf(DatabaseMigrationExtensions.UniqueEmailMigration) - 1];
            await db.GetService<IMigrator>().MigrateAsync(before);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail", "EmailConfirmed",
                    "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "LoginMethod", "CreatedAt", "IsDeactivated")
                VALUES ('1', 'ben', 'BEN', 'ben@example.org', 'BEN@EXAMPLE.ORG', true, false, false, true, 0, 'Local', now(), false),
                       ('2', 'jdoe', 'JDOE', 'Ben@example.org', 'BEN@EXAMPLE.ORG', true, false, false, true, 0, 'Ldap', now(), false)
                """);
        }

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1)));
        Assert.Contains("1 email address(es)", e.Message);

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Contains(DatabaseMigrationExtensions.UniqueEmailMigration, await db.Database.GetPendingMigrationsAsync());
            await db.Database.ExecuteSqlRawAsync("""UPDATE "AspNetUsers" SET "Email" = NULL, "NormalizedEmail" = NULL WHERE "Id" = '2'""");
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task One_resource_per_booking_keeps_single_resource_bookings_and_deletes_the_others()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_OneResourcePerBooking")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "OpeningHoursSchedules" ("Id", "Name", "NormalizedName") VALUES (1, 'Lab', 'LAB');
                INSERT INTO "Resources" ("Id", "Name", "NormalizedName", "BookableByAll", "DefaultScheduleId", "EndRule", "Instances",
                    "PricePerHour", "SlotMinutes")
                VALUES (1, 'Laser cutter', 'LASER CUTTER', true, 1, 'WithinOpeningHours', 1, 2, 30),
                       (2, 'Prusa MK4', 'PRUSA MK4', true, 1, 'WithinOpeningHours', 1, 1, 30);
                INSERT INTO "Bookings" ("Id", "CreatedAt", "Culture", "Start", "End", "ScheduledAt", "SendReminder")
                VALUES (1, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:00', now(), true),
                       (2, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:00', now(), true),
                       (3, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:00', now(), true);
                INSERT INTO "BookingItems" ("Id", "BookingId", "ResourceId", "ResourceName", "PricePerHour")
                VALUES (1, 1, 1, 'Laser cutter', 2), (2, 1, 2, 'Prusa MK4', 1), (3, 2, 2, 'Prusa MK4 (old name)', 1.5);
                INSERT INTO "ResourceOptions" ("Id", "Name", "NormalizedName") VALUES (1, 'Material', 'MATERIAL');
                INSERT INTO "ResourceOptionValues" ("Id", "OptionId", "Name", "NormalizedName", "PriceMode", "PricePerHour", "UsableByAll")
                VALUES (1, 1, 'PLA', 'PLA', 'Adds', 0.5, true);
                INSERT INTO "BookingItemValues" ("BookingItemId", "ValueId", "OptionName", "ValueName", "PricePerHour", "PriceMode")
                VALUES (2, 1, 'Material', 'PETG', 0.7, 'Adds'), (3, 1, 'Material', 'PLA', 0.5, 'Adds');
                INSERT INTO "BookingChanges" ("BookingId", "At", "Kind", "Fields") VALUES (1, now(), 'Created', '[]'), (2, now(), 'Created', '[]');
                INSERT INTO "BookingAttributeValues" ("BookingId", "Key", "Label", "Position", "Type", "Value")
                VALUES (1, 'terms', 'Terms', 0, 'Checkbox', 'true');
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var booking = Assert.Single(await db.Bookings.AsNoTracking().Include(b => b.Values).ToListAsync());
            Assert.Equal((2, 2, "Prusa MK4 (old name)", 1.5m), (booking.Id, booking.ResourceId, booking.ResourceName, booking.PricePerHour));
            var value = Assert.Single(booking.Values);
            Assert.Equal(("Material", "PLA", 0.5m, (int?)1), (value.OptionName, value.ValueName, value.PricePerHour, value.ValueId));
            // History and attributes of the deleted booking go with it; those of the kept booking stay.
            Assert.Equal([2], await db.BookingChanges.Select(c => c.BookingId).ToListAsync());
            Assert.Empty(await db.BookingAttributeValues.ToListAsync());
        }
    }

    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var scope = _services.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.HasPendingModelChanges());
    }
}
