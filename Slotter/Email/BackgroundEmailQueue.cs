using System.Globalization;
using System.Threading.Channels;

namespace Slotter.Email;

/// <summary>
/// Sends account emails that visitors trigger without signing in (registration, new confirmation link, password reset) after the
/// response, so that the response time does not tell whether an email was sent and thus whether an address has an account
/// (decision 054). Each send runs in its own scope with the UI culture of the request that queued it.
/// </summary>
public sealed class BackgroundEmailQueue(IServiceScopeFactory scopes, ILogger<BackgroundEmailQueue> logger) : BackgroundService
{
    /// <summary>Queued sends above which new ones are dropped with a warning, so a flood cannot exhaust memory.</summary>
    internal const int Capacity = 10_000;

    private readonly Channel<Item> _channel = Channel.CreateBounded<Item>(
        new BoundedChannelOptions(Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    private readonly Lock _lock = new();
    private int _pending;
    private TaskCompletionSource _idle = Idle();

    /// <summary>Queues <paramref name="send"/>; it gets the services of a new scope.</summary>
    public void Enqueue(Func<IServiceProvider, Task> send)
    {
        lock (_lock)
        {
            if (_pending++ == 0)
            {
                _idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        if (!_channel.Writer.TryWrite(new Item(send, CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture)))
        {
            logger.LogWarning("Email queue is full ({Capacity}); an account email was dropped.", Capacity);
            Done();
        }
    }

    /// <summary>Completes when every queued send has finished, e.g. before tests read the sent emails.</summary>
    public Task WhenIdleAsync()
    {
        lock (_lock)
        {
            return _idle.Task;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                CultureInfo.CurrentCulture = item.Culture;
                CultureInfo.CurrentUICulture = item.UiCulture;
                await using var scope = scopes.CreateAsyncScope();
                await item.Send(scope.ServiceProvider);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Queued account email failed.");
            }
            finally
            {
                Done();
            }
        }
    }

    private void Done()
    {
        lock (_lock)
        {
            if (--_pending == 0)
            {
                _idle.TrySetResult();
            }
        }
    }

    private static TaskCompletionSource Idle()
    {
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        idle.SetResult();
        return idle;
    }

    private sealed record Item(Func<IServiceProvider, Task> Send, CultureInfo Culture, CultureInfo UiCulture);
}
