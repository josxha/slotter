using System.Globalization;
using Slotter.Localization;

namespace Slotter.Events;

/// <summary>
/// Every minute: cancels events below their minimum number of participants at the deadline (see <see cref="EventService.CancelBelowMinimumAsync"/>),
/// cancels bookings and registrations not paid by their deadline (see <see cref="Slotter.Bookings.BookingService.ExpireUnpaidAsync"/>),
/// ends the waiting-list entries of events that have started and notifies waiting users of free places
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
                // First: expired registrations must not count toward the minimum, and places they free are announced in the same run.
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<Slotter.Bookings.BookingService>().ExpireUnpaidAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<EventRegistrationService>().ExpireUnpaidAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Cancelling unpaid bookings and registrations failed.");
            }

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                // Before the waiting lists, so events cancelled for too few participants end their waiting lists in the same run.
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
