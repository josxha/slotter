using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Slotter.Data;

public static class DatabaseMigrationExtensions
{
    /// <summary>Default upper bound for applying migrations, including the wait for EF's migration lock.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Key of the session advisory lock held while migrating (arbitrary, fixed, differs from <see cref="WriteLock.Key"/>).
    /// EF's own migration lock is released when the first migration's transaction commits, so two instances could apply
    /// the next migration twice.
    /// </summary>
    public const long MigrationLockKey = 0x534C4F4D; // "SLOM"

    /// <summary>
    /// Applies pending EF Core migrations. Logs the pending migrations and any failure.
    /// Throws <see cref="TimeoutException"/> after <paramref name="timeout"/>, e.g. while another instance holds the migration lock.
    /// </summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, TimeSpan timeout)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Npgsql serializes migrations with a table lock; the write lock's timeout would end the wait after 30 s.
        db.SkipWriteLock = true;
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseMigrationExtensions));
        using var cts = new CancellationTokenSource(timeout);

        try
        {
            // Session lock on its own unpooled connection: closing it ends the session and frees the lock in every case
            // (cancelled right after the grant, broken connection), while a pooled connection would keep holding it.
            var lockConnectionString = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()) { Pooling = false };
            await using var lockConnection = new NpgsqlConnection(lockConnectionString.ConnectionString);
            await lockConnection.OpenAsync(cts.Token);
            await ExecuteAsync(lockConnection, $"SELECT pg_advisory_lock({MigrationLockKey})", cts.Token);

            var pending = (await db.Database.GetPendingMigrationsAsync(cts.Token)).ToList();
            if (pending.Count == 0)
            {
                logger.LogInformation("Database schema is up to date");
                // Also on every later start: a start that stopped after the migration committed has not upgraded the data yet.
                await UpgradeDataAsync(db, scope.ServiceProvider.GetRequiredService<IOptions<Configuration.AppOptions>>().Value.ContentLanguage, logger, cts.Token);
                await db.EnsureInstanceSettingsAsync(cts.Token);
                return;
            }

            // On a new database the checked tables do not exist yet and hold no data.
            if (!pending.Contains(InitialMigration))
            {
                foreach (var (migration, check) in PreChecks.Where(c => pending.Contains(c.Key)))
                {
                    logger.LogInformation("Checking data before migration {Migration}", migration);
                    await check(lockConnection, logger, cts.Token);
                }
            }

            logger.LogInformation("Applying {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
            await db.Database.MigrateAsync(cts.Token);
            logger.LogInformation("Migrations applied");
            await UpgradeDataAsync(db, scope.ServiceProvider.GetRequiredService<IOptions<Configuration.AppOptions>>().Value.ContentLanguage, logger, cts.Token);

            await db.EnsureInstanceSettingsAsync(cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            var message = $"Applying migrations did not finish within {timeout}. Check whether another instance is migrating " +
                          "or the database is unreachable.";
            logger.LogCritical("{Message}", message);
            throw new TimeoutException(message);
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Applying migrations failed");
            throw;
        }
    }

    /// <summary>Creates the settings row of this installation with a new random instance ID, once.</summary>
    public static Task EnsureInstanceSettingsAsync(this ApplicationDbContext db, CancellationToken ct = default) =>
        db.Database.ExecuteSqlRawAsync(
            "INSERT INTO \"InstanceSettings\" (\"Id\", \"InstanceId\") VALUES (1, {0}) ON CONFLICT (\"Id\") DO NOTHING", [Guid.NewGuid()], ct);

    private const string InitialMigration = "20261206165841_InitialCreate";

    /// <summary>
    /// Checks that run before a pending migration on an existing database. A check throws when the data does not allow the
    /// migration; then nothing is migrated and the operator fixes the data (see docs/get-started, "Update").
    /// </summary>
    private static readonly Dictionary<string, Func<NpgsqlConnection, ILogger, CancellationToken, Task>> PreChecks = new()
    {
        [UniqueEmailMigration] = EnsureNoDuplicateEmailsAsync,
    };

    /// <summary>Makes the normalized email unique; fails on existing duplicates.</summary>
    internal const string UniqueEmailMigration = "20261217142858_UniqueAccountEmail";

    /// <summary>
    /// Lists accounts that share an email before the unique index is created, so an administrator can fix them.
    /// Slotter does not clear emails by itself; the start fails until the duplicates are resolved.
    /// </summary>
    private static async Task EnsureNoDuplicateEmailsAsync(NpgsqlConnection connection, ILogger logger, CancellationToken ct)
    {
        const string sql = """
            SELECT "NormalizedEmail", string_agg("UserName", ', ' ORDER BY "UserName")
            FROM "AspNetUsers"
            WHERE "NormalizedEmail" IS NOT NULL
            GROUP BY "NormalizedEmail"
            HAVING count(*) > 1
            ORDER BY "NormalizedEmail"
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        var duplicates = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                duplicates.Add($"{reader.GetString(0)}: {reader.GetString(1)}");
            }
        }

        if (duplicates.Count == 0)
        {
            return;
        }

        foreach (var duplicate in duplicates)
        {
            logger.LogCritical("Accounts with the same email: {Duplicate}", duplicate);
        }

        throw new InvalidOperationException(
            $"{duplicates.Count} email address(es) are used by more than one account. Change or remove the email of all but one " +
            "account each (listed above), then start Slotter again. See the update guide.");
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken ct)
    {
        // No command timeout: the wait for the lock is bounded by the caller's token.
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 0 };
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Converts data the migrations leave for C# code; a no-op when nothing is left.</summary>
    private static async Task UpgradeDataAsync(ApplicationDbContext db, string contentLanguage, ILogger logger, CancellationToken ct)
    {
        if (await Bookables.ResourceSettingsUpgrade.RunAsync(db, contentLanguage, ct))
        {
            logger.LogInformation("Resource settings moved to group defaults");
        }
    }
}
