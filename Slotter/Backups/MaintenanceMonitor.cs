using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Backups;

/// <summary>
/// Whether a restore runs in any instance sharing the database. Polled every <see cref="Interval"/> for the maintenance notice;
/// writes check the database directly (see <see cref="WriteLock"/>).
/// </summary>
public sealed class MaintenanceMonitor(IServiceScopeFactory scopeFactory, ILogger<MaintenanceMonitor> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Key of the session advisory lock a restore holds on its own connection (arbitrary, fixed, differs from <see cref="Data.WriteLock.Key"/>).
    /// The lock ends with the connection, so a crashed restore cannot leave the instance in maintenance.
    /// </summary>
    public const long RestoreLockKey = 0x534C4F52; // "SLOR"

    /// <summary>Returns true while a restore runs on this database (any instance).</summary>
    public const string ActiveSql =
        "SELECT EXISTS (SELECT 1 FROM pg_catalog.pg_locks WHERE locktype = 'advisory' AND granted AND classid = 0 AND objid = 1397509970 " +
        "AND objsubid = 1 AND database = (SELECT oid FROM pg_catalog.pg_database WHERE datname = current_database()))";

    private volatile bool _active;

    public bool IsActive => _active;

    /// <summary>Raised when <see cref="IsActive"/> changes.</summary>
    public event Action? Changed;

    /// <summary>Sets the state at once, e.g. when this instance starts or ends a restore.</summary>
    public void Set(bool active)
    {
        if (_active == active)
        {
            return;
        }

        _active = active;
        Changed?.Invoke();
    }

    public async Task<bool> QueryAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync(ct);
        await using (db)
        {
            return (await db.Database.SqlQueryRaw<bool>(ActiveSql + " AS \"Value\"").ToListAsync(ct)).Single();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                Set(await QueryAsync(stoppingToken));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogDebug(ex, "Maintenance state query failed.");
            }
        }
    }
}
