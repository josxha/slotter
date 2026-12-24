using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Slotter.Email;

namespace Slotter.Tests.Email;

public sealed class BackgroundEmailQueueTests : IAsyncLifetime
{
    private readonly ServiceProvider _services = new ServiceCollection().AddScoped<Marker>().BuildServiceProvider();
    private readonly BackgroundEmailQueue _queue;

    public BackgroundEmailQueueTests() =>
        _queue = new BackgroundEmailQueue(_services.GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundEmailQueue>.Instance);

    public Task InitializeAsync() => _queue.StartAsync(CancellationToken.None);

    public async Task DisposeAsync()
    {
        await _queue.StopAsync(CancellationToken.None);
        _queue.Dispose();
        await _services.DisposeAsync();
    }

    private sealed class Marker;

    [Fact]
    public async Task Idle_without_sends()
    {
        Assert.True(_queue.WhenIdleAsync().IsCompleted);
        await _queue.WhenIdleAsync();
    }

    [Fact]
    public async Task Sends_run_in_order_with_the_culture_of_the_request_and_their_own_scope()
    {
        var runs = new List<(string Culture, Marker Marker)>();
        var release = new TaskCompletionSource();
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
            _queue.Enqueue(async sp =>
            {
                await release.Task;
                runs.Add((CultureInfo.CurrentUICulture.Name, sp.GetRequiredService<Marker>()));
            });
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            _queue.Enqueue(sp =>
            {
                runs.Add((CultureInfo.CurrentUICulture.Name, sp.GetRequiredService<Marker>()));
                return Task.CompletedTask;
            });
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }

        var idle = _queue.WhenIdleAsync();
        Assert.False(idle.IsCompleted);
        release.SetResult();
        await idle.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["de", "en"], runs.Select(r => r.Culture));
        Assert.NotSame(runs[0].Marker, runs[1].Marker);
    }

    [Fact]
    public async Task A_failing_send_does_not_stop_the_queue()
    {
        var sent = false;
        _queue.Enqueue(_ => throw new InvalidOperationException("SMTP down"));
        _queue.Enqueue(_ =>
        {
            sent = true;
            return Task.CompletedTask;
        });

        await _queue.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(sent);
    }

    [Fact]
    public async Task Sends_beyond_the_capacity_are_dropped()
    {
        var release = new TaskCompletionSource();
        var count = 0;
        for (var i = 0; i < BackgroundEmailQueue.Capacity + 2; i++)
        {
            _queue.Enqueue(async _ =>
            {
                await release.Task;
                Interlocked.Increment(ref count);
            });
        }

        release.SetResult();
        await _queue.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(30));

        // The reader may already hold the first item, so one more than the capacity can be accepted.
        Assert.InRange(count, BackgroundEmailQueue.Capacity, BackgroundEmailQueue.Capacity + 1);
    }
}
