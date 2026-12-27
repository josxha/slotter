using System.Globalization;
using Slotter.Localization;

namespace Slotter.Events;

/// <summary>
/// Every minute: cancels events below their minimum number of participants at the deadline (see <see cref="EventService.CancelBelowMinimumAsync"/>),
/// ends the waiting-list entries of events that have started and fills places that became free outside a user operation
/// (see <see cref="EventRegistrationService.ProcessAsync"/>).
/// </summary>
public sealed class WaitingListService(IServiceScopeFactory scopeFactory, TimeProvider time, ILogger<WaitingListService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Notices to responsible users have no request culture here; use the app's default instead of the server's.
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(LocalizationExtensions.DefaultCulture);
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                // First, so events cancelled for too few participants end their waiting lists in the same run.
                await scope.ServiceProvider.GetRequiredService<EventService>().CancelBelowMinimumAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Checking minimum numbers of participants failed.");
            }

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EventRegistrationService>().ProcessAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Processing waiting lists failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
