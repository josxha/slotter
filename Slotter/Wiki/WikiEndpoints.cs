using Slotter.Wiki;

namespace Microsoft.AspNetCore.Routing;

public static class WikiEndpoints
{
    /// <summary>
    /// <c>GET /wiki/export.zip</c> downloads all pages the user may read as Markdown files; <c>GET /wiki/{address}/export.md</c> one page.
    /// Visitors who are not signed in get the pages for everyone.
    /// </summary>
    public static IEndpointRouteBuilder MapWikiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/wiki/export.zip", async (HttpContext http, WikiExport export) =>
        {
            var file = await export.AllAsync(http.User, http.RequestAborted);
            return Results.File(file.Content, file.ContentType, file.Name);
        });
        endpoints.MapGet("/wiki/{address}/export.md", async (string address, HttpContext http, WikiExport export) =>
            await export.PageAsync(http.User, address, http.RequestAborted) is { } file
                ? Results.File(file.Content, file.ContentType, file.Name)
                : Results.NotFound());
        return endpoints;
    }
}
