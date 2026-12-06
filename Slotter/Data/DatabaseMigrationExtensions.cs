using Microsoft.EntityFrameworkCore;

namespace Slotter.Data;

public static class DatabaseMigrationExtensions
{
    /// <summary>Default upper bound for applying migrations, including the wait for EF's migration lock.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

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
            var pending = (await db.Database.GetPendingMigrationsAsync(cts.Token)).ToList();
            if (pending.Count == 0)
            {
                logger.LogInformation("Database schema is up to date");
                return;
            }

            logger.LogInformation("Applying {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
            await db.Database.MigrateAsync(cts.Token);
            logger.LogInformation("Migrations applied");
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
}
