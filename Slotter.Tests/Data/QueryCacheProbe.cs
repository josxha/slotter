using EFCoreSecondLevelCacheInterceptor;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Slotter.Data;

namespace Slotter.Tests.Data;

/// <summary>Collects query cache events and checks that only catalog queries were stored.</summary>
public sealed class QueryCacheProbe
{
    private readonly List<EFCacheableLogEvent> _events = [];

    public void Record(EFCacheableLogEvent e)
    {
        lock (_events)
        {
            _events.Add(e);
        }
    }

    public IReadOnlyList<EFCacheableLogEvent> Events
    {
        get
        {
            lock (_events)
            {
                return _events.ToList();
            }
        }
    }

    /// <summary>SQL of every stored query result.</summary>
    public IEnumerable<string> Stored => Events.Where(e => e.EventId == CacheableLogEventId.QueryResultCached).Select(e => e.CommandText ?? "");

    /// <summary>Fails if any stored query result read a table outside <see cref="QueryCache.CachedTypes"/>.</summary>
    public void AssertOnlyCatalogCached(IModel model)
    {
        // Owned types (booking settings) have one entity type per owner; all of them map to cached tables.
        var cached = model.GetEntityTypes().Where(e => QueryCache.CachedTypes.Contains(e.ClrType)).Select(e => e.GetTableName()).OfType<string>().ToHashSet();
        var others = model.GetEntityTypes().Select(t => t.GetTableName()).OfType<string>().Where(t => !cached.Contains(t)).Distinct().ToList();
        var leaked = Stored.FirstOrDefault(sql => others.Any(t => sql.Contains($"\"{t}\"", StringComparison.Ordinal)));
        Assert.True(leaked is null, $"Query outside the catalog was cached: {leaked}");
    }
}
