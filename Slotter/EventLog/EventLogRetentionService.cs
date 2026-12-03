using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.EventLog;

/// <summary>Deletes events older than <see cref="EventLogOptions.RetentionDays"/> at startup and every 24 hours.</summary>
public sealed class EventLogRetentionService(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<EventLogOptions> options,
    TimeProvider time,
    ILogger<EventLogRetentionService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await CleanupAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Event log cleanup failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Deletes expired events; returns the number of deleted rows.</summary>
    public async Task<int> CleanupAsync(CancellationToken ct = default)
    {
        var cutoff = time.GetUtcNow().UtcDateTime.AddDays(-options.CurrentValue.RetentionDays);
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var deleted = await db.EventLogEntries.Where(e => e.OccurredAt < cutoff).ExecuteDeleteAsync(ct);
        logger.LogInformation("Deleted {Count} events older than {Cutoff:o}.", deleted, cutoff);
        return deleted;
    }
}
