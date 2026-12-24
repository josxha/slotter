namespace Slotter.Branding;

/// <summary>Serves the configured logo and tab icon to everyone; 404 when not configured.</summary>
public static class BrandingEndpoints
{
    public static IEndpointRouteBuilder MapBrandingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/branding").AllowAnonymous();
        group.MapGet("/logo", (BrandingAssets branding, HttpContext context) => Serve(branding.Logo, context));
        group.MapGet("/favicon", (BrandingAssets branding, HttpContext context) => Serve(branding.Favicon, context));
        return endpoints;
    }

    private static IResult Serve(BrandingFile? file, HttpContext context)
    {
        if (file is null)
        {
            return Results.NotFound();
        }

        var headers = context.Response.Headers;
        // Pages link the file with its content hash, so that URL can be cached for good; other URLs are revalidated.
        headers.CacheControl = context.Request.Query["v"] == file.Version ? "public, max-age=31536000, immutable" : "no-cache";
        headers.XContentTypeOptions = "nosniff";
        if (file.ContentType == "image/svg+xml")
        {
            // Opened directly, an SVG is a document on this origin; the sandbox keeps scripts in it from running.
            headers.ContentSecurityPolicy = "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:";
        }

        return Results.File(file.Content, file.ContentType);
    }
}
