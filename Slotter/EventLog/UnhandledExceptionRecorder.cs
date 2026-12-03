using Microsoft.AspNetCore.Diagnostics;

namespace Slotter.EventLog;

/// <summary>
/// Records unhandled request exceptions as Error events. Returns false so the exception handler middleware
/// logs the exception (with stack trace) to the technical log and renders the error page.
/// </summary>
public sealed class UnhandledExceptionRecorder(IServiceScopeFactory scopeFactory) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var recorder = scope.ServiceProvider.GetRequiredService<IEventRecorder>();
        await recorder.RecordAsync(new EventRecord(
            EventLevel.Error,
            EventCategory.System,
            EventTypes.System.UnhandledException,
            EventActor.From(httpContext.User),
            Details: new Dictionary<string, string>
            {
                [EventDetailKeys.Path] = httpContext.Request.Path.Value ?? "",
                [EventDetailKeys.ExceptionType] = exception.GetType().FullName ?? exception.GetType().Name,
            },
            RequestId: httpContext.TraceIdentifier), CancellationToken.None);
        return false;
    }
}
