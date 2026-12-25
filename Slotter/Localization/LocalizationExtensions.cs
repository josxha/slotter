using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Localization;

namespace Slotter.Localization;

public static class LocalizationExtensions
{
    public const string DefaultCulture = "en";

    public static readonly string[] SupportedCultures = [DefaultCulture, "de"];

    /// <summary>The supported culture for <paramref name="name"/>: itself or its parent language (de-AT → de); null if unsupported.</summary>
    public static CultureInfo? Supported(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        if (SupportedCultures.Contains(name))
        {
            return CultureInfo.GetCultureInfo(name);
        }

        var dash = name.IndexOf('-');
        return dash > 0 && SupportedCultures.Contains(name[..dash]) ? CultureInfo.GetCultureInfo(name[..dash]) : null;
    }

    // Culture of signed-in users is their preferred culture; otherwise the culture cookie (explicit choice in this browser), then
    // the browser's Accept-Language header. Regional variants such as de-AT fall back to their parent culture.
    public static IServiceCollection AddAppLocalization(this IServiceCollection services)
    {
        services.AddLocalization();
        services.AddScoped<PreferredCultures>();
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(DefaultCulture)
                .AddSupportedCultures(SupportedCultures)
                .AddSupportedUICultures(SupportedCultures);

            options.RequestCultureProviders =
            [
                new PreferredCultureProvider(),
                new CookieRequestCultureProvider(),
                new AcceptLanguageHeaderRequestCultureProvider()
            ];
        });

        return services;
    }

    public static IEndpointConventionBuilder MapCultureEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Signed in, the choice also becomes the account's preferred culture; the cookie keeps it for this browser after signing out.
        return endpoints.MapGet("/culture/set", async (HttpContext context, PreferredCultures preferred, string culture, string? redirectUri) =>
        {
            if (SupportedCultures.Contains(culture))
            {
                if (context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value is { } userId)
                {
                    await preferred.SetAsync(userId, culture, context.RequestAborted);
                }

                context.Response.Cookies.Append(
                    CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                    new CookieOptions
                    {
                        Expires = DateTimeOffset.UtcNow.AddYears(1),
                        IsEssential = true,
                        SameSite = SameSiteMode.Lax
                    });
            }

            // Only allow local redirects to prevent open redirects.
            return TypedResults.LocalRedirect(IsLocalUrl(redirectUri) ? redirectUri! : "~/");
        });
    }

    private static bool IsLocalUrl(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'));
}
