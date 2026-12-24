using System.Diagnostics;

namespace Slotter.EventLog;

/// <summary>
/// Middleware that records unhandled request exceptions as Error events and rethrows them, so the exception handler
/// (or the developer exception page) logs the stack trace to the technical log and renders the response.
/// </summary>
public sealed class UnhandledExceptionRecorder(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IEventRecorder recorder)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && context.RequestAborted.IsCancellationRequested))
        {
            await RecordAsync(context, ex, recorder);
            throw;
        }
    }

    private static Task RecordAsync(HttpContext context, Exception exception, IEventRecorder recorder) =>
        recorder.RecordAsync(new EventRecord(
            EventLevel.Error,
            EventCategory.System,
            EventTypes.System.UnhandledException,
            EventActor.From(context.User),
            Details: new Dictionary<string, string>
            {
                [EventDetailKeys.Path] = Slotter.Calendar.CalendarFeedEndpoints.HideToken(context.Request.Path.Value ?? ""),
                [EventDetailKeys.ExceptionType] = exception.GetType().FullName ?? exception.GetType().Name,
            },
            // Same value as the error page shows.
            RequestId: Activity.Current?.Id ?? context.TraceIdentifier), CancellationToken.None);
}
