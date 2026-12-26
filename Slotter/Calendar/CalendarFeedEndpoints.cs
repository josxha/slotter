using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Options;
using Slotter.Configuration;

namespace Slotter.Calendar;

/// <summary>Serves subscription feeds at <c>/calendar/{token}.ics</c> without sign-in; 404 without body for any invalid link.</summary>
public static class CalendarFeedEndpoints
{
    public const string ContentType = "text/calendar; charset=utf-8";

    private const string Prefix = "/calendar/";

    /// <summary>The path with the token of a subscription link replaced, for logs and the event log.</summary>
    public static string HideToken(string path) =>
        path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) && path.Length > Prefix.Length ? Prefix + "{token}" : path;

    public static IEndpointRouteBuilder MapCalendarFeedEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // HEAD lets clients check a link.
        endpoints.MapMethods(Prefix + "{file}", [HttpMethods.Get, HttpMethods.Head], ServeAsync).AllowAnonymous();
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

        var headers = context.Response.Headers;
        headers.CacheControl = "no-cache";
        headers["Referrer-Policy"] = "no-referrer";
        headers.XContentTypeOptions = "nosniff";
        if (HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.ContentType = ContentType;
            return Results.Ok();
        }

        var body = CalendarFeedWriter.Write($"{app.Value.Name} – {feed.UserName}", feeds.Entries(feed, BaseUri(context, app.Value)),
            time.GetUtcNow().UtcDateTime);
        return Results.Text(body, ContentType);
    }

    /// <summary><c>App:PublicUrl</c>, or the request's base URL while none is configured; ends with a slash.</summary>
    public static Uri BaseUri(HttpContext context, AppOptions app) =>
        app.PublicUrl.Length > 0
            ? app.PublicBaseUri()
            : new Uri($"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/", UriKind.Absolute);
}
