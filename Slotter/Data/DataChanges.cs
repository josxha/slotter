using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Slotter.Data;

/// <summary>
/// Reports the entity types whose tables were written by committed database commands of this process: after the command without a transaction, or
/// after the commit of its transaction. Covers <c>SaveChanges</c>, <c>ExecuteUpdate</c>/<c>ExecuteDelete</c> and raw SQL through
/// EF Core; cascade deletes inside the database report only the table of the statement.
/// </summary>
public sealed class DataChanges(ILogger<DataChanges> logger)
{
    /// <summary>Raised with the written entity types. Handlers run synchronously on the writing thread and must be short.</summary>
    public event Action<IReadOnlySet<Type>>? Committed;

    internal void Raise(IReadOnlySet<Type> types)
    {
        foreach (var handler in Committed?.GetInvocationList().Cast<Action<IReadOnlySet<Type>>>() ?? [])
        {
            try
            {
                handler(types);
            }
            catch (Exception ex)
            {
                // A failing subscriber must not fail the write that already succeeded.
                logger.LogError(ex, "Data change handler failed");
            }
        }
    }
}

/// <summary>Feeds <see cref="DataChanges"/> from executed commands and committed transactions.</summary>
public sealed class DataChangeInterceptor(DataChanges changes) : DbCommandInterceptor, IDbTransactionInterceptor
{
    private readonly ConditionalWeakTable<DbTransaction, HashSet<Type>> _pending = new();

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Written(command, eventData.Context);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        Written(command, eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        Written(command, eventData.Context);
        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        Written(command, eventData.Context);
        return ValueTask.FromResult(result);
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Committed(transaction);

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Committed(transaction);
        return Task.CompletedTask;
    }

    private void Written(DbCommand command, DbContext? context)
    {
        var tables = QueryCache.WrittenTable().Matches(command.CommandText)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (context is null || tables.Count == 0)
        {
            return;
        }

        var types = context.Model.GetEntityTypes()
            .Where(e => e.GetTableName() is { } table && tables.Contains(table))
            .Select(e => e.ClrType)
            .ToHashSet();

        if (command.Transaction is { } transaction)
        {
            // A rolled back transaction is never committed; its entry goes with the transaction object.
            _pending.GetValue(transaction, _ => []).UnionWith(types);
        }
        else
        {
            changes.Raise(types);
        }
    }

    private void Committed(DbTransaction transaction)
    {
        if (_pending.TryGetValue(transaction, out var types))
        {
            _pending.Remove(transaction);
            changes.Raise(types);
        }
    }
}

public static class DataChangeExtensions
{
    public static IServiceCollection AddDataChanges(this IServiceCollection services)
    {
        services.TryAddSingleton<DataChanges>();
        services.TryAddSingleton<DataChangeInterceptor>();
        return services;
    }

    /// <summary>Adds the change interceptor to a context when <see cref="AddDataChanges"/> was called.</summary>
    public static DbContextOptionsBuilder UseDataChanges(this DbContextOptionsBuilder builder, IServiceProvider services) =>
        services.GetService<DataChangeInterceptor>() is { } interceptor ? builder.AddInterceptors(interceptor) : builder;
}
