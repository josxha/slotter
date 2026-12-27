using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Slotter.Data;

namespace Slotter.Users;

/// <summary>
/// Sets <see cref="ApplicationUser.LastActivityAt"/>: on sign-in always, on requests at most once per account and UTC day.
/// The cache entry per account and day keeps request tracking to one database write per day and process.
/// </summary>
public sealed class AccountActivity(IDbContextFactory<ApplicationDbContext> dbFactory, IMemoryCache cache, TimeProvider time)
{
    public async Task SignedInAsync(string userId, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActivityAt, now), ct);
        cache.Set(Key(userId, now), true, TimeSpan.FromDays(1));
    }

    public async Task RequestAsync(string userId, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var key = Key(userId, now);
        if (cache.TryGetValue(key, out _))
        {
            return;
        }

        var today = now.Date;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Users.Where(u => u.Id == userId && (u.LastActivityAt == null || u.LastActivityAt < today))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActivityAt, now), ct);
        cache.Set(key, true, TimeSpan.FromDays(1));
    }

    private static string Key(string userId, DateTime utc) => $"activity:{userId}:{utc:yyyy-MM-dd}";
}

/// <summary>Records activity of authenticated requests through <see cref="AccountActivity"/>.</summary>
public sealed class AccountActivityMiddleware(RequestDelegate next, ILogger<AccountActivityMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, AccountActivity activity)
    {
        // In a view as user (view-as) the activity is the viewer's, not the viewed user's.
        if ((Slotter.ViewAs.ViewClaims.Read(context.User)?.ViewerId ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value) is { } userId)
        {
            try
            {
                await activity.RequestAsync(userId, context.RequestAborted);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Tracking must not break requests.
                logger.LogWarning(e, "Could not record activity of account {UserId}.", userId);
            }
        }

        await next(context);
    }
}
