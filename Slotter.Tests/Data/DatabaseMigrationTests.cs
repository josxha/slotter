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
    public async Task Applies_all_migrations_to_new_database_and_seeds_the_built_in_roles()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
        var roles = await db.Roles.OrderBy(r => r.Name).Select(r => new { r.Id, r.Name, r.NormalizedName }).ToListAsync();
        Assert.Equal(BuiltInRoles.All.Select(r => new { r.Id, Name = (string?)r.Name, NormalizedName = (string?)r.NormalizedName }), roles);
    }

    [Fact]
    public async Task Up_to_date_database_is_left_unchanged()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Start_without_pending_migrations_upgrades_resources_left_unconverted()
    {
        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));
        await using (var scope = _services.CreateAsyncScope())
        {
            // As left by a start that stopped after the migration committed.
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var schedule = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Lab", NormalizedName = "LAB" };
            db.OpeningHoursSchedules.Add(schedule);
            await db.SaveChangesAsync();
            db.Resources.Add(new Slotter.Bookables.Resource
            {
                Name = "Laser cutter", NormalizedName = "LASER CUTTER", Instances = 1, Overrides = Slotter.Bookables.ResourceOverrides.Unmigrated,
                OwnDefaultScheduleId = schedule.Id, Own = { BookableByAll = true },
            });
            await db.SaveChangesAsync();
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using var check = _services.CreateAsyncScope();
        var resource = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().Resources.SingleAsync();
        Assert.Equal(("Other", Slotter.Bookables.ResourceOverrides.None), (resource.Group!.Name, resource.Overrides));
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
            Assert.Equal(("Material", "PLA", 0.5m, (int?)1), (value.OptionName, value.ValueName, value.Price, value.ValueId));
            // History and attributes of the deleted booking go with it; those of the kept booking stay.
            Assert.Equal([2], await db.BookingChanges.Select(c => c.BookingId).ToListAsync());
            Assert.Empty(await db.BookingAttributeValues.ToListAsync());
        }
    }

    [Fact]
    public async Task Signed_in_users_role_renames_a_custom_role_with_the_same_name()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_AddSignedInUsersRole")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "AspNetRoles" ("Id", "Name", "NormalizedName") VALUES ('custom', 'signed-in users', 'SIGNED-IN USERS');
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var names = (await db.Roles.AsNoTracking().Select(r => r.Id + ":" + r.Name).ToListAsync()).Order(StringComparer.Ordinal);
            Assert.Equal([$"{BuiltInRoles.SignedInUsersId}:Signed-in users", $"{BuiltInRoles.AdministratorId}:Administrator", "custom:Signed-in users (custom)"], names);
        }
    }

    [Fact]
    public async Task Price_unit_makes_existing_prices_prices_per_hour_and_keeps_totals()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_PriceUnit")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "OpeningHoursSchedules" ("Id", "Name", "NormalizedName") VALUES (1, 'Lab', 'LAB');
                INSERT INTO "Resources" ("Id", "Name", "NormalizedName", "BookableByAll", "DefaultScheduleId", "EndRule", "Instances",
                    "PricePerHour", "SlotMinutes", "BufferBeforeMinutes", "BufferAfterMinutes")
                VALUES (1, 'Prusa MK4', 'PRUSA MK4', true, 1, 'WithinOpeningHours', 1, 1.25, 30, 0, 0);
                INSERT INTO "ResourceOptions" ("Id", "Name", "NormalizedName") VALUES (1, 'Material', 'MATERIAL');
                INSERT INTO "ResourceOptionValues" ("Id", "OptionId", "Name", "NormalizedName", "PriceMode", "PricePerHour", "UsableByAll")
                VALUES (1, 1, 'PLA', 'PLA', 'Adds', 0.5, true);
                INSERT INTO "Bookings" ("Id", "CreatedAt", "Culture", "Start", "End", "ScheduledAt", "SendReminder", "ResourceId",
                    "ResourceName", "PricePerHour")
                VALUES (1, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:30', now(), true, 1, 'Prusa MK4', 1.75);
                INSERT INTO "BookingValues" ("BookingId", "ValueId", "OptionName", "ValueName", "PricePerHour", "PriceMode")
                VALUES (1, 1, 'Material', 'PLA', 0.5, 'Adds');
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var resource = await db.Resources.AsNoTracking().SingleAsync();
            Assert.Equal((1.25m, Slotter.Bookables.PriceUnit.Hour), (resource.Price, resource.PriceUnit));
            var value = await db.ResourceOptionValues.AsNoTracking().SingleAsync();
            Assert.Equal((0.5m, Slotter.Bookables.PriceUnit.Hour), (value.Price, value.PriceUnit));
            var booking = await db.Bookings.AsNoTracking().Include(b => b.Values).SingleAsync();
            Assert.Equal((1.75m, 0m, 2.63m), (booking.PricePerHour, booking.PricePerDay, booking.Total));
            var booked = Assert.Single(booking.Values);
            Assert.Equal((0.5m, Slotter.Bookables.PriceUnit.Hour), (booked.Price, booked.PriceUnit));
        }
    }

    [Fact]
    public async Task Moves_payment_marks_of_registrations_to_the_payment_table()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.IndexOf("20261218123000_BookingPayments") - 1]);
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
    public async Task Down_migration_restores_marks_whose_latest_payment_is_paid_and_drops_the_payment_table()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.IndexOf("20261218123000_BookingPayments");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migrations[index]);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "EmailConfirmed", "PhoneNumberConfirmed",
                "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "LoginMethod", "CreatedAt", "IsDeactivated")
            VALUES ('desk', 'desk', 'DESK', true, false, false, true, 0, 'Local', now(), false);
            INSERT INTO "Events" ("Id", "Name", "Start", "End", "Status", "RegistrationAccess", "RegistrationEnabled", "CreatedAt", "ChangedAt")
            VALUES (1, 'Workshop', '2030-01-14 09:00', '2030-01-14 12:00', 'Scheduled', 'AllUsers', true, now(), now());
            INSERT INTO "EventRegistrations" ("Id", "EventId", "Answers", "Culture", "RegisteredAt", "ScheduledAt", "SendReminder", "Status")
            VALUES (1, 1, '{{}}', 'en', now(), now(), false, 'Registered'),
                   (2, 1, '{{}}', 'en', now(), now(), false, 'Registered'),
                   (3, 1, '{{}}', 'en', now(), now(), false, 'Registered');
            INSERT INTO "Payments" ("EventRegistrationId", "Status", "At", "ById")
            VALUES (1, 'Paid', '2030-01-10 10:00', 'desk'),
                   (2, 'Paid', '2030-01-10 10:00', 'desk'), (2, 'NotPaid', '2030-01-11 10:00', 'desk'),
                   (3, 'NotPaid', '2030-01-10 10:00', 'desk'), (3, 'Paid', '2030-01-12 10:00', NULL);
            """);

        await migrator.MigrateAsync(migrations[index - 1]);

        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        var rows = new List<(int, DateTime?, string?)>();
        await using (var command = new NpgsqlCommand("""SELECT "Id", "PaidAt", "PaidById" FROM "EventRegistrations" ORDER BY "Id" """, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetDateTime(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
            }
        }

        Assert.Equal([(1, new DateTime(2030, 1, 10, 10, 0, 0), "desk"), (2, null, null), (3, new DateTime(2030, 1, 12, 10, 0, 0), null)], rows);
        await using var table = new NpgsqlCommand("""SELECT to_regclass('"Payments"') IS NULL""", connection);
        Assert.True((bool)(await table.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task Completion_roles_move_to_their_own_table_and_back()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.IndexOf("20261224110500_EventCompletionRoles");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migrations[index - 1]);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetRoles" ("Id", "Name", "NormalizedName") VALUES ('laser', 'Laser', 'LASER');
            INSERT INTO "Events" ("Id", "Name", "Start", "End", "Status", "RegistrationAccess", "RegistrationEnabled", "CreatedAt", "ChangedAt", "CompletionRoleId")
            VALUES (1, 'Introduction', '2030-01-14 09:00', '2030-01-14 12:00', 'Scheduled', 'AllUsers', true, now(), now(), 'laser'),
                   (2, 'Meeting', '2030-01-14 09:00', '2030-01-14 12:00', 'Scheduled', 'AllUsers', true, now(), now(), NULL);
            """);

        await migrator.MigrateAsync(migrations[index]);
        Assert.Equal([(1, "laser")], (await db.EventCompletionRoles.AsNoTracking().ToListAsync()).Select(r => (r.EventId, r.RoleId)));

        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetRoles" ("Id", "Name", "NormalizedName") VALUES ('basics', 'Basics', 'BASICS');
            INSERT INTO "EventCompletionRoles" ("EventId", "RoleId") VALUES (1, 'basics');
            """);
        await migrator.MigrateAsync(migrations[index - 1]);

        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        var rows = new List<(int, string?)>();
        await using (var command = new NpgsqlCommand("""SELECT "Id", "CompletionRoleId" FROM "Events" ORDER BY "Id" """, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
            }
        }

        // One of several roles survives the downgrade: the smallest id.
        Assert.Equal([(1, "basics"), (2, null)], rows);
    }

    [Fact]
    public async Task Roles_with_manage_roles_get_manage_role_members()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.IndexOf("20261224110600_RoleMemberPermission");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migrations[index - 1]);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetRoles" ("Id", "Name", "NormalizedName") VALUES ('managers', 'Role managers', 'ROLE MANAGERS'), ('log', 'Log readers', 'LOG READERS');
            INSERT INTO "AspNetRoleClaims" ("RoleId", "ClaimType", "ClaimValue")
            VALUES ('managers', 'slotter:permission', 'ManageRoles'), ('log', 'slotter:permission', 'ViewEventLog');
            """);

        await migrator.MigrateAsync(migrations[index]);
        var claims = await db.RoleClaims.AsNoTracking().OrderBy(c => c.RoleId).ThenBy(c => c.ClaimValue).Select(c => c.RoleId + ":" + c.ClaimValue).ToListAsync();
        Assert.Equal(["log:ViewEventLog", "managers:ManageRoleMembers", "managers:ManageRoles"], claims);

        await migrator.MigrateAsync(migrations[index - 1]);
        Assert.DoesNotContain(await db.RoleClaims.AsNoTracking().Select(c => c.ClaimValue).ToListAsync(), v => v == Permissions.ManageRoleMembers);
    }

    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var scope = _services.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Event_bookings_without_user_clears_the_user_of_event_bookings_only()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_EventBookingsWithoutUser")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled",
                    "LockoutEnabled", "AccessFailedCount", "LoginMethod", "CreatedAt", "IsDeactivated")
                VALUES ('1', 'ben', 'BEN', true, false, false, true, 0, 'Local', now(), false);
                INSERT INTO "OpeningHoursSchedules" ("Id", "Name", "NormalizedName") VALUES (1, 'Lab', 'LAB');
                INSERT INTO "Resources" ("Id", "Name", "NormalizedName", "BookableByAll", "DefaultScheduleId", "EndRule", "Instances",
                    "BufferAfterMinutes", "BufferBeforeMinutes", "Price", "SlotMinutes", "PriceUnit")
                VALUES (1, 'Laser cutter', 'LASER CUTTER', true, 1, 'WithinOpeningHours', 2, 0, 0, 0, 30, 'Hour');
                INSERT INTO "Events" ("Id", "Name", "Start", "End", "ResponsibleUserId", "CreatedAt", "ChangedAt", "Status",
                    "RegistrationEnabled", "RegistrationAccess")
                VALUES (1, 'Intro', '2027-01-04 13:00', '2027-01-04 14:00', '1', now(), now(), 'Scheduled', false, 'AllUsers');
                INSERT INTO "Bookings" ("Id", "UserId", "EventId", "CreatedAt", "Culture", "Start", "End", "ScheduledAt", "SendReminder",
                    "ResourceId", "ResourceName", "PricePerHour", "PricePerDay")
                VALUES (1, '1', 1, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:00', now(), false, 1, 'Laser cutter', 0, 0),
                       (2, '1', NULL, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:00', now(), false, 1, 'Laser cutter', 0, 0);
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal([(1, (string?)null), (2, "1")],
                (await db.Bookings.AsNoTracking().OrderBy(b => b.Id).Select(b => new { b.Id, b.UserId }).ToListAsync()).Select(b => (b.Id, b.UserId)));
        }
    }

    [Fact]
    public async Task Shared_booking_fields_merge_identical_fields_and_keep_answers()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_SharedBookingFields")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "OpeningHoursSchedules" ("Id", "Name", "NormalizedName") VALUES (1, 'Lab', 'LAB');
                INSERT INTO "ResourceGroups" ("Id", "Name", "NormalizedName") VALUES (1, '3D printers', '3D PRINTERS'), (2, 'Laser cutters', 'LASER CUTTERS');
                INSERT INTO "Resources" ("Id", "Name", "NormalizedName", "BookableByAll", "DefaultScheduleId", "EndRule", "Instances",
                    "Price", "PriceUnit", "SlotMinutes", "BufferBeforeMinutes", "BufferAfterMinutes", "GroupId")
                VALUES (1, 'Prusa MK4', 'PRUSA MK4', true, 1, 'WithinOpeningHours', 1, 0, 'Hour', 30, 0, 0, 1);
                INSERT INTO "BookingFields" ("Id", "ResourceGroupId", "ResourceId", "Position", "Label", "Type", "MaxLength", "Choices", "Required", "Phase", "FilledBy")
                VALUES (1, 1, NULL, 0, 'Paid by', 'Select', 0, '["Team","Cost centre"]', false, 'Booking', 'User'),
                       (2, 2, NULL, 0, 'Paid by', 'Select', 0, '["Team","Cost centre"]', true, 'Booking', 'User'),
                       (3, 2, NULL, 1, 'Paid by', 'Select', 0, '["Team"]', false, 'Booking', 'User'),
                       (4, NULL, 1, 0, 'Notes', 'Text', 200, '[]', false, 'Booking', 'User'),
                       (5, NULL, 1, 1, 'Notes', 'Text', 200, '[]', true, 'Booking', 'User'),
                       (6, NULL, 1, 2, 'Material', 'Text', 100, '[]', false, 'Booking', 'User');
                INSERT INTO "Bookings" ("Id", "CreatedAt", "Culture", "Start", "End", "ScheduledAt", "SendReminder", "ResourceId", "ResourceName")
                VALUES (1, now(), 'en', '2027-01-04 13:00', '2027-01-04 14:30', now(), true, 1, 'Prusa MK4');
                INSERT INTO "BookingFieldValues" ("BookingId", "FieldId", "Position", "Label", "Type", "Phase", "FilledBy", "GivenBy", "Items", "Value")
                VALUES (1, 2, 0, 'Paid by', 'Select', 'Booking', 'User', 'User', '[]', 'Team'),
                       (1, 4, 1, 'Notes', 'Text', 'Booking', 'User', 'User', '[]', ''),
                       (1, 5, 2, 'Notes', 'Text', 'Booking', 'User', 'User', '[]', 'Fragile');
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            // Fields 1 and 2 are identical; 3 differs in its choices. Fields 4 and 5 are identical on one resource: one assignment, required.
            Assert.Equal([1, 3, 4, 6], await db.BookingFields.AsNoTracking().OrderBy(f => f.Id).Select(f => f.Id).ToListAsync());
            var assignments = (await db.BookingFieldAssignments.AsNoTracking().ToListAsync())
                .OrderBy(a => a.ResourceGroupId).ThenBy(a => a.ResourceId).ThenBy(a => a.Position)
                .Select(a => (a.ResourceGroupId, a.ResourceId, a.FieldId, a.Position, a.Required)).ToList();
            Assert.Equal([
                ((int?)null, (int?)1, 4, 1, true), (null, 1, 6, 2, false),
                (1, null, 1, 1, false),
                (2, null, 1, 1, true), (2, null, 3, 2, false)], assignments);
            // Answers move to the kept field; of two answers to merged fields the non-empty one stays.
            Assert.Equal([(1, "Team"), (4, "Fragile")], (await db.BookingFieldValues.AsNoTracking().OrderBy(v => v.FieldId).ToListAsync())
                .Select(v => (v.FieldId ?? 0, v.Value)));
        }
    }

    [Fact]
    public async Task Remove_event_moved_templates_keeps_the_other_templates()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_RemoveEventMovedTemplates")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "EmailTemplates" ("Type", "Culture", "Subject", "BodyHtml", "ActionLabel", "UpdatedAt")
                VALUES ('EventMoved', 'en', 's', 'b', 'a', now()), ('EventMoved', 'de', 's', 'b', 'a', now()),
                       ('EventCancelled', 'en', 's', 'b', 'a', now());
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(["EventCancelled:en"], await db.EmailTemplates.AsNoTracking().Select(t => t.Type + ":" + t.Culture).ToListAsync());
        }
    }

    /// <summary>Spec scenarios "Same labels numbered on update" (booking-fields) and "Former name translations" (content-translations).</summary>
    [Fact]
    public async Task Internal_names_name_fields_by_their_label_and_keep_option_translations()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_InternalNames")) - 1]);
            await db.Database.ExecuteSqlRawAsync($$"""
                INSERT INTO "BookingFields" ("Id", "Label", "Type", "MaxLength", "Choices", "Phase", "FilledBy")
                VALUES (1, 'Purpose', 'Text', 200, '[]', 'Booking', 'User'),
                       (2, ' purpose ', 'Text', 100, '[]', 'Booking', 'User'),
                       (3, 'Purpose (2)', 'Text', 200, '[]', 'Booking', 'User'),
                       (4, '{{new string('x', 150)}}', 'Text', 200, '[]', 'Booking', 'User');
                """);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "ResourceOptions" ("Id", "Name", "NormalizedName", "Translations") VALUES (1, 'Material', 'MATERIAL', CAST({0} AS jsonb));
                """, """{"de": {"Name": "Werkstoff"}}""");
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var fields = await db.BookingFields.AsNoTracking().OrderBy(f => f.Id).ToListAsync();
            Assert.Equal([("Purpose", "PURPOSE"), ("purpose (2)", "PURPOSE (2)"), ("Purpose (2) (2)", "PURPOSE (2) (2)"), (new string('x', 100), new string('X', 100))],
                fields.Select(f => (f.Name, f.NormalizedName)));
            Assert.Equal(" purpose ", fields[1].Label);
            var option = await db.ResourceOptions.AsNoTracking().SingleAsync();
            Assert.Equal(("Material", null, "Werkstoff"), (option.Name, option.DisplayName, option.Translations["de"].Name));
        }
    }

    [Fact]
    public async Task Instance_names_number_the_instances_of_resources_with_several()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var migrations = db.Database.GetMigrations().ToList();
            await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_InstanceNames")) - 1]);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "OpeningHoursSchedules" ("Id", "Name", "NormalizedName") VALUES (1, 'Lab', 'LAB');
                INSERT INTO "ResourceGroups" ("Id", "Name", "NormalizedName") VALUES (1, '3D printers', '3D PRINTERS');
                INSERT INTO "Resources" ("Id", "Name", "NormalizedName", "BookableByAll", "DefaultScheduleId", "EndRule", "Instances",
                    "Price", "PriceUnit", "SlotMinutes", "BufferBeforeMinutes", "BufferAfterMinutes", "GroupId", "Overrides")
                VALUES (1, 'Prusa MK4', 'PRUSA MK4', true, 1, 'WithinOpeningHours', 3, 0, 'Hour', 30, 0, 0, 1, 0),
                       (2, 'Laser cutter', 'LASER CUTTER', true, 1, 'WithinOpeningHours', 1, 0, 'Hour', 30, 0, 0, 1, 0);
                """);
        }

        await _services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var instances = await db.ResourceInstances.AsNoTracking().OrderBy(i => i.ResourceId).ThenBy(i => i.Position).ToListAsync();
            Assert.Equal([(1, "1", 0), (1, "2", 1), (1, "3", 2)], instances.Select(i => (i.ResourceId, i.Name, i.Position)));
        }
    }
}
