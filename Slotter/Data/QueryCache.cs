using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Slotter.Bookables;
using Slotter.OpeningHours;

namespace Slotter.Data;

/// <summary>Settings of the second-level query cache, bound from the "QueryCache" configuration section.</summary>
public sealed class QueryCacheOptions
{
    public const string SectionName = "QueryCache";

    public bool Enabled { get; set; } = true;

    /// <summary>Absolute lifetime of a cached result. Bounds how long a result read during a concurrent write can stay stale.</summary>
    public int ExpirationMinutes { get; set; } = 10;
}

/// <summary>
/// Second-level cache for catalog queries (EFCoreSecondLevelCacheInterceptor, in-memory).
/// Only queries that read nothing but <see cref="CachedTypes"/> are cached. These types hold no user data, so a cached
/// result never depends on who asks. Queries inside explicit transactions (booking and blocked-time writes) are not cached.
/// </summary>
public static partial class QueryCache
{
    /// <summary>Catalog entities: resources, groups, options, opening hours and role names. Must not reference users.</summary>
    public static readonly IReadOnlyList<Type> CachedTypes =
    [
        typeof(Resource), typeof(ResourceRole), typeof(ResourceRoleSchedule), typeof(ResourceGroup),
        typeof(ResourceOption), typeof(ResourceOptionValue), typeof(ResourceOptionValueRole), typeof(ResourceOptionAssignment),
        typeof(OpeningHoursSchedule), typeof(WeeklyTimeWindow), typeof(OpeningHoursException), typeof(ExceptionTimeWindow),
        typeof(IdentityRole),
    ];

    /// <summary>Registers the cache. <paramref name="onEvent"/> receives cache hits and stores (tests).</summary>
    public static IServiceCollection AddQueryCache(this IServiceCollection services, IConfiguration configuration,
        Action<EFCacheableLogEvent>? onEvent = null)
    {
        var options = configuration.GetSection(QueryCacheOptions.SectionName).Get<QueryCacheOptions>() ?? new QueryCacheOptions();
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(options));
        if (!options.Enabled)
        {
            return services;
        }

        var lifetime = TimeSpan.FromMinutes(options.ExpirationMinutes);
        services.AddEFSecondLevelCache(o =>
        {
            o.UseMemoryCacheProvider(CacheExpirationMode.Absolute, lifetime)
                .CacheQueriesContainingTypes(CacheExpirationMode.Absolute, lifetime, TableTypeComparison.ContainsOnly, CachedTypes.ToArray())
                .CacheLockOptions(EFLockMode.Keyed, TimeSpan.FromSeconds(15))
                .UseCacheKeyPrefix("slotter:");
            if (onEvent is not null)
            {
                o.ConfigureLogging(true, onEvent);
            }
        });
        services.AddSingleton<QueryCacheInvalidator>();
        return services;
    }

    /// <summary>Adds the cache interceptors to a context when the cache is enabled.</summary>
    public static DbContextOptionsBuilder UseQueryCache(this DbContextOptionsBuilder builder, IServiceProvider services) =>
        services.GetService<QueryCacheInvalidator>() is { } invalidator
            ? builder.AddInterceptors(services.GetRequiredService<SecondLevelCacheInterceptor>(), invalidator)
            : builder;

    /// <summary>Table written by an INSERT, UPDATE or DELETE statement; also matches each statement of a batch.</summary>
    [GeneratedRegex("""\b(?:INSERT\s+INTO|UPDATE|DELETE\s+FROM)\s+"(\w+)"\s""", RegexOptions.IgnoreCase)]
    internal static partial Regex WrittenTable();
}

/// <summary>
/// Clears the whole query cache after a write to a cached table. Clearing everything covers rows the
/// database deletes by cascade, which the interceptor's per-table invalidation cannot see, and bulk updates
/// (<c>ExecuteDelete</c>), which it does not intercept. Catalog writes are rare administrative actions.
/// A write inside a transaction clears on commit, so no concurrent reader caches the old rows after the clear.
/// </summary>
public sealed class QueryCacheInvalidator(IEFCacheServiceProvider cache) : DbCommandInterceptor, IDbTransactionInterceptor
{
    private readonly ConditionalWeakTable<DbTransaction, object> _pending = new();
    private HashSet<string>? _tables;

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
        if (context is null || !TouchesCachedTables(command.CommandText, context))
        {
            return;
        }

        if (command.Transaction is { } transaction)
        {
            _pending.AddOrUpdate(transaction, this);
        }
        else
        {
            cache.ClearAllCachedEntries();
        }
    }

    private void Committed(DbTransaction transaction)
    {
        if (_pending.Remove(transaction))
        {
            cache.ClearAllCachedEntries();
        }
    }

    private bool TouchesCachedTables(string sql, DbContext context)
    {
        var tables = _tables ??= QueryCache.CachedTypes
            .Select(t => context.Model.FindEntityType(t)?.GetTableName())
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return QueryCache.WrittenTable().Matches(sql).Any(m => tables.Contains(m.Groups[1].Value));
    }
}
