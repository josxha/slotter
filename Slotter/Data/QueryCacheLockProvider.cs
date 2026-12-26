using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.Options;

namespace Slotter.Data;

/// <summary>
/// The query cache's <see cref="LockProvider"/>, except that disposing it does nothing. Its <c>Dispose</c> (AsyncKeyedLock 8.1.7)
/// enumerates the lock pool without taking the pool's lock, so a query that releases a lock while the app stops makes it throw
/// "Collection was modified", and a lock that is still held would be released on a disposed semaphore. The provider lives as long
/// as the app, and nothing reads the semaphores' <c>AvailableWaitHandle</c>, so they hold no kernel handle to release.
/// Remove it once EFCoreSecondLevelCacheInterceptor depends on AsyncKeyedLock 9 or later, whose pool disposal does not throw.
/// </summary>
internal sealed class QueryCacheLockProvider(IOptions<EFCoreSecondLevelCacheSettings> settings) : ILockProvider
{
    private readonly LockProvider _inner = new(settings);

    public Task<T> ExecuteWithLockAsync<T>(string lockKey, Func<CancellationToken, Task<T>> func, CancellationToken cancellationToken = default) =>
        _inner.ExecuteWithLockAsync(lockKey, func, cancellationToken);

    public T ExecuteWithLock<T>(string lockKey, Func<T> func, CancellationToken cancellationToken = default) =>
        _inner.ExecuteWithLock(lockKey, func, cancellationToken);

    public void Dispose()
    {
        // See the class summary: the pool is left to the garbage collector.
    }
}
