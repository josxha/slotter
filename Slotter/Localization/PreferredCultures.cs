using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Slotter.Data;

namespace Slotter.Localization;

/// <summary>
/// Reads and sets <see cref="ApplicationUser.PreferredCulture"/>. Reads are cached per account so the request culture provider does
/// not query the database on every request; writes through this class update the cache, so other browsers of the account get the new
/// language at their next request.
/// </summary>
public sealed class PreferredCultures(IDbContextFactory<ApplicationDbContext> dbFactory, IMemoryCache cache)
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);

    /// <summary>The supported preferred culture of the account, or null.</summary>
    public async Task<string?> GetAsync(string userId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey(userId), out Entry? entry) && entry is not null)
        {
            return entry.Culture;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stored = await db.Users.Where(u => u.Id == userId).Select(u => u.PreferredCulture).FirstOrDefaultAsync(ct);
        var culture = LocalizationExtensions.Supported(stored)?.Name;
        Remember(userId, culture);
        return culture;
    }

    /// <summary>Sets the preferred culture; ignores unsupported cultures.</summary>
    public async Task SetAsync(string userId, string culture, CancellationToken ct = default)
    {
        if (LocalizationExtensions.Supported(culture) is not { } supported)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredCulture, supported.Name), ct);
        Remember(userId, supported.Name);
    }

    /// <summary>Sets <paramref name="culture"/> if the account has no preferred culture yet.</summary>
    public async Task EnsureAsync(string userId, CultureInfo culture, CancellationToken ct = default)
    {
        if (await GetAsync(userId, ct) is not null || LocalizationExtensions.Supported(culture.Name) is not { } supported)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var updated = await db.Users.Where(u => u.Id == userId && (u.PreferredCulture == null || u.PreferredCulture == ""))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredCulture, supported.Name), ct);
        if (updated > 0)
        {
            Remember(userId, supported.Name);
        }
        else
        {
            // Set meanwhile, or the account is gone: read again next time.
            cache.Remove(CacheKey(userId));
        }
    }

    private void Remember(string userId, string? culture) =>
        cache.Set(CacheKey(userId), new Entry(culture), new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheLifetime });

    /// <summary>Cache entry of an account; tests that change the column directly remove it.</summary>
    public static string CacheKey(string userId) => $"preferred-culture:{userId}";

    private sealed record Entry(string? Culture);
}
