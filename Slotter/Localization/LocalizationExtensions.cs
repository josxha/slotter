using Microsoft.AspNetCore.Localization;

namespace Slotter.Localization;

public static class LocalizationExtensions
{
    public const string DefaultCulture = "en";

    public static readonly string[] SupportedCultures = [DefaultCulture, "de"];

    // Culture is taken from the culture cookie (explicit user choice) first, then from the browser's
    // Accept-Language header. Regional variants such as de-AT fall back to their parent culture.
    public static IServiceCollection AddAppLocalization(this IServiceCollection services)
    {
        services.AddLocalization();
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(DefaultCulture)
                .AddSupportedCultures(SupportedCultures)
                .AddSupportedUICultures(SupportedCultures);

            options.RequestCultureProviders =
            [
                new CookieRequestCultureProvider(),
                new AcceptLanguageHeaderRequestCultureProvider()
            ];
        });

        return services;
    }

    public static IEndpointConventionBuilder MapCultureEndpoints(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapGet("/culture/set", (HttpContext context, string culture, string? redirectUri) =>
        {
            if (SupportedCultures.Contains(culture))
            {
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
