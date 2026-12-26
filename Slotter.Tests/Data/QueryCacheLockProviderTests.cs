using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Data;

public sealed class QueryCacheLockProviderTests
{
    private static readonly IOptions<EFCoreSecondLevelCacheSettings> Settings = Options.Create(new EFCoreSecondLevelCacheSettings
    {
        CacheLockOptions = new EFCacheLockOptions { Mode = EFLockMode.Keyed, Timeout = TimeSpan.FromSeconds(1) },
    });

    [Fact]
    public void Query_cache_resolves_QueryCacheLockProvider()
    {
        using var f = new AccessControlFixture();

        Assert.IsType<QueryCacheLockProvider>(f.Services.GetRequiredService<ILockProvider>());
    }

    [Fact]
    public async Task Dispose_while_locks_are_released_does_not_throw()
    {
        // The library's provider threw in about one of six rounds; 50 rounds catch a return to it with near certainty.
        for (var round = 0; round < 50; round++)
        {
            var provider = new QueryCacheLockProvider(Settings);
            // Released locks fill the pool that Dispose used to enumerate.
            for (var i = 0; i < 30; i++)
            {
                await provider.ExecuteWithLockAsync($"warm-{i}", _ => Task.FromResult(i));
            }

            var stop = false;
            var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                for (var i = 0; !Volatile.Read(ref stop); i++)
                {
                    await provider.ExecuteWithLockAsync($"key-{i % 50}", _ => Task.FromResult(i));
                }
            })).ToArray();
            await Task.Delay(2);

            provider.Dispose();

            Volatile.Write(ref stop, true);
            await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
}
