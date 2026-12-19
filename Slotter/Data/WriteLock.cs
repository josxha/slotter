using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Slotter.Data;

/// <summary>
/// Serializes writing transactions: every transaction EF Core starts (explicit or by <c>SaveChanges</c>, which always uses
/// one, see <see cref="ApplicationDbContext"/>) first takes one transaction-scoped advisory lock. Services can then check
/// availability, conflicts or "last administrator" and save in one transaction without another transaction changing the
/// checked rows in between. The lock is released on commit or rollback. Reads outside transactions do not wait.
/// Not serialized: <c>ExecuteUpdate</c>, <c>ExecuteDelete</c> and raw SQL outside a transaction, and migrations
/// (<see cref="ApplicationDbContext.SkipWriteLock"/>), which Npgsql serializes with a table lock and which may wait longer
/// than <see cref="Timeout"/>.
/// </summary>
public static class WriteLock
{
    /// <summary>Key of the advisory lock (arbitrary, fixed).</summary>
    public const long Key = 0x534C4F54; // "SLOT"

    /// <summary>
    /// Waiting longer for the lock fails the transaction instead of hanging (e.g. a second context of the same request).
    /// Applies only to taking this lock; the transaction then runs with the server's default lock timeout.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static readonly DbTransactionInterceptor Interceptor = new LockOnBegin();

    private sealed class LockOnBegin : DbTransactionInterceptor
    {
        public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
        {
            if (Skip(eventData)) return result;
            // Checked before waiting for the lock (a restore holds it for its whole run) and after it (a restore that
            // started while this transaction waited).
            ThrowIfMaintenance(connection, result, eventData);
            using var command = Command(connection, result);
            command.ExecuteNonQuery();
            ThrowIfMaintenance(connection, result, eventData);
            return result;
        }

        public override async ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData,
            DbTransaction result, CancellationToken cancellationToken = default)
        {
            if (Skip(eventData)) return result;
            await ThrowIfMaintenanceAsync(connection, result, eventData, cancellationToken);
            await using var command = Command(connection, result);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await ThrowIfMaintenanceAsync(connection, result, eventData, cancellationToken);
            return result;
        }

        private static bool Skip(TransactionEndEventData eventData) => eventData.Context is ApplicationDbContext { SkipWriteLock: true };

        /// <summary>Writes are rejected while a restore runs (see <see cref="Backups.InstanceSettings"/>); the restore itself is exempt.</summary>
        private static bool CheckMaintenance(TransactionEndEventData eventData) => eventData.Context is not ApplicationDbContext { IgnoreMaintenance: true };

        private static void ThrowIfMaintenance(DbConnection connection, DbTransaction transaction, TransactionEndEventData eventData)
        {
            if (!CheckMaintenance(eventData)) return;
            using var check = MaintenanceCommand(connection, transaction);
            if (check.ExecuteScalar() is true) throw new Backups.MaintenanceException();
        }

        private static async Task ThrowIfMaintenanceAsync(DbConnection connection, DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken ct)
        {
            if (!CheckMaintenance(eventData)) return;
            await using var check = MaintenanceCommand(connection, transaction);
            if (await check.ExecuteScalarAsync(ct) is true) throw new Backups.MaintenanceException();
        }

        private static DbCommand MaintenanceCommand(DbConnection connection, DbTransaction transaction)
        {
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = Backups.MaintenanceMonitor.ActiveSql;
            return command;
        }

        private static DbCommand Command(DbConnection connection, DbTransaction transaction)
        {
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"SET LOCAL lock_timeout = '{(int)Timeout.TotalMilliseconds}ms'; SELECT pg_advisory_xact_lock({Key}); " +
                                  "SET LOCAL lock_timeout = DEFAULT";
            return command;
        }
    }
}
