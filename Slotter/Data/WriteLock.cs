using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Slotter.Data;

/// <summary>
/// Serializes writing transactions: every transaction EF Core starts (explicit or by <c>SaveChanges</c>) first takes one
/// transaction-scoped advisory lock. Services can then check availability, conflicts or "last administrator" and save
/// in one transaction without another transaction changing the checked rows in between. The lock is released on commit
/// or rollback. Reads outside transactions do not wait.
/// </summary>
public static class WriteLock
{
    /// <summary>Key of the advisory lock (arbitrary, fixed).</summary>
    public const long Key = 0x534C4F54; // "SLOT"

    /// <summary>Waiting longer fails the transaction instead of hanging (e.g. a second context of the same request).</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static readonly DbTransactionInterceptor Interceptor = new LockOnBegin();

    private sealed class LockOnBegin : DbTransactionInterceptor
    {
        public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
        {
            using var command = Command(connection, result);
            command.ExecuteNonQuery();
            return result;
        }

        public override async ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData,
            DbTransaction result, CancellationToken cancellationToken = default)
        {
            await using var command = Command(connection, result);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return result;
        }

        private static DbCommand Command(DbConnection connection, DbTransaction transaction)
        {
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"SET LOCAL lock_timeout = '{(int)Timeout.TotalMilliseconds}ms'; SELECT pg_advisory_xact_lock({Key})";
            return command;
        }
    }
}
