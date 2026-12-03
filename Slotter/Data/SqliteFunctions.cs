using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Slotter.Data;

/// <summary>
/// Replaces SQLite's ASCII-only <c>lower()</c>/<c>upper()</c> with Unicode-aware versions, so that
/// <c>ToLower()</c> in LINQ queries also folds umlauts.
/// </summary>
public static class SqliteFunctions
{
    public static readonly DbConnectionInterceptor Interceptor = new RegisterOnOpen();

    public static void Register(SqliteConnection connection)
    {
        connection.CreateFunction("lower", (string? s) => s?.ToLowerInvariant(), isDeterministic: true);
        connection.CreateFunction("upper", (string? s) => s?.ToUpperInvariant(), isDeterministic: true);
    }

    private sealed class RegisterOnOpen : DbConnectionInterceptor
    {
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            if (connection is SqliteConnection sqlite)
            {
                Register(sqlite);
            }
        }

        public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            ConnectionOpened(connection, eventData);
            return Task.CompletedTask;
        }
    }
}
