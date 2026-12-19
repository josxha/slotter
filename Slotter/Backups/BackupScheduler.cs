using Npgsql;
using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;
using Slotter.Data;

namespace Slotter.Backups;

/// <summary>
/// Runs scheduled backups and their retention. Re-reads the schedule every <see cref="PollInterval"/>, so changes from any instance apply
/// without restart. Each scheduled time is claimed with a row in <see cref="BackupRun"/>; only the instance that inserts it runs the backup.
/// </summary>
public sealed class BackupScheduler(IServiceScopeFactory scopeFactory, LocalClock clock, TimeProvider time, ILogger<BackupScheduler> logger)
    : BackgroundService
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    private DateTime _since = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _since = clock.UtcNow;
        using var timer = new PeriodicTimer(PollInterval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunDueAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Scheduled backup check failed.");
            }
        }
    }

    /// <summary>Runs the latest scheduled time that passed since the last check, if any; returns the backup's file name.</summary>
    public async Task<string?> RunDueAsync(CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<BackupService>();
        var schedule = await service.GetScheduleAsync(ct);
        var now = clock.UtcNow;
        DateTime? due = null;
        for (var next = BackupScheduleRules.NextOccurrence(schedule, _since, clock.Zone); next is { } n && n <= now;
             next = BackupScheduleRules.NextOccurrence(schedule, n, clock.Zone))
        {
            due = n;
        }

        _since = now;
        if (due is null || !await ClaimAsync(scope.ServiceProvider, due.Value, ct))
        {
            return null;
        }

        var result = await service.CreateAsSystemAsync(BackupKind.Scheduled, schedule.Sections, schedule.WithoutSecrets, ct);
        await service.ApplyRetentionAsync(schedule, ct);
        return result.Value?.FileName;
    }

    private async Task<bool> ClaimAsync(IServiceProvider services, DateTime scheduledFor, CancellationToken ct)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync(ct);
        // Columns are "timestamp without time zone" holding UTC, as for other entities.
        var inserted = await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO \"BackupRuns\" (\"ScheduledFor\", \"StartedAt\") VALUES (@p0, @p1) ON CONFLICT DO NOTHING",
            [Timestamp("p0", scheduledFor), Timestamp("p1", clock.UtcNow)], ct);
        return inserted == 1;
    }

    private static NpgsqlParameter Timestamp(string name, DateTime value) =>
        new(name, NpgsqlTypes.NpgsqlDbType.Timestamp) { Value = DateTime.SpecifyKind(value, DateTimeKind.Unspecified) };
}
