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
    public async Task Moves_payment_marks_of_registrations_to_the_payment_table()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.IndexOf("20261218002324_BookingPayments") - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "EmailConfirmed", "PhoneNumberConfirmed",
                    "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "LoginMethod", "CreatedAt", "IsDeactivated")
                VALUES ('desk', 'desk', 'DESK', true, false, false, true, 0, 'Local', now(), false);
                INSERT INTO "Events" ("Id", "Name", "Start", "End", "Status", "RegistrationAccess", "RegistrationEnabled", "CreatedAt", "ChangedAt")
                VALUES (1, 'Workshop', '2030-01-14 09:00', '2030-01-14 12:00', 'Scheduled', 'AllUsers', true, now(), now());
                INSERT INTO "EventRegistrations" ("Id", "EventId", "Answers", "Culture", "RegisteredAt", "ScheduledAt", "SendReminder", "Status", "PaidAt", "PaidById")
                VALUES (1, 1, '{{}}', 'en', now(), now(), false, 'Registered', '2030-01-10 10:00', 'desk'),
                       (2, 1, '{{}}', 'en', now(), now(), false, 'Registered', NULL, NULL);
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var payment = await db.Payments.SingleAsync();
            Assert.Equal((1, Slotter.Payments.PaymentStatus.Paid, new DateTime(2030, 1, 10, 10, 0, 0), "desk"),
                (payment.EventRegistrationId, payment.Status, payment.At, payment.ById));
            Assert.Null(payment.BookingId);
        }
    }

    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var scope = _services.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.HasPendingModelChanges());
    }
}
