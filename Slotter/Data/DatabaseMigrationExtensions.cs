using Microsoft.EntityFrameworkCore;

namespace Slotter.Data;

public static class DatabaseMigrationExtensions
{
    /// <summary>Default upper bound for applying migrations, including the wait for EF's migration lock.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Applies pending EF Core migrations. Logs the pending migrations and any failure.
    /// Throws <see cref="TimeoutException"/> after <paramref name="timeout"/>, e.g. when an interrupted run left
    /// its row in <c>__EFMigrationsLock</c> (SQLite waits for that row indefinitely).
    /// </summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, TimeSpan timeout)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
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
            var message = $"Applying migrations did not finish within {timeout}. If no other instance is migrating, " +
                          "a previous run was interrupted and left the migration lock: run " +
                          "DELETE FROM \"__EFMigrationsLock\"; on the database and restart.";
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
