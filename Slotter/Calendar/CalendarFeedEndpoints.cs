using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Options;
using Slotter.Configuration;

namespace Slotter.Calendar;

/// <summary>Serves subscription feeds at <c>/calendar/{token}.ics</c> without sign-in; 404 without body for any invalid link.</summary>
public static class CalendarFeedEndpoints
{
    public const string ContentType = "text/calendar; charset=utf-8";

    public static IEndpointRouteBuilder MapCalendarFeedEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/calendar/{file}", ServeAsync).AllowAnonymous();
        return endpoints;
    }

    private static async Task<IResult> ServeAsync(string file, HttpContext context, CalendarFeedService feeds, IOptions<AppOptions> app,
        TimeProvider time, CancellationToken ct)
    {
        if (!file.EndsWith(".ics", StringComparison.Ordinal) || await feeds.GetFeedAsync(file[..^4], ct) is not { } feed)
        {
            // Calendar apps get no page for an invalid link.
            if (context.Features.Get<IStatusCodePagesFeature>() is { } pages)
            {
                pages.Enabled = false;
            }

            return Results.NotFound();
        }

        var baseUri = BaseUri(context, app.Value);
        var body = CalendarFeedWriter.Write($"{app.Value.Name} – {feed.UserName}", feeds.Entries(feed, baseUri), time.GetUtcNow().UtcDateTime);
        var headers = context.Response.Headers;
        headers.CacheControl = "no-cache";
        headers["Referrer-Policy"] = "no-referrer";
        headers.XContentTypeOptions = "nosniff";
        return Results.Text(body, ContentType);
    }

    /// <summary><c>App:PublicUrl</c>, or the request's base URL while none is configured; ends with a slash.</summary>
    public static Uri BaseUri(HttpContext context, AppOptions app) =>
        app.PublicUrl.Length > 0
            ? app.PublicBaseUri()
            : new Uri($"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/", UriKind.Absolute);
}
