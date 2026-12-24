using Serilog.Core;
using Serilog.Events;

namespace Slotter.Calendar;

/// <summary>Hides the token of a subscription link in the request path that ASP.NET Core adds to every log entry of a request.</summary>
public sealed class CalendarFeedTokenEnricher : ILogEventEnricher
{
    private const string RequestPath = "RequestPath";

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (logEvent.Properties.TryGetValue(RequestPath, out var value) && value is ScalarValue { Value: string path }
            && CalendarFeedEndpoints.HideToken(path) is var hidden && hidden != path)
        {
            logEvent.AddOrUpdateProperty(new LogEventProperty(RequestPath, new ScalarValue(hidden)));
        }
    }
}
