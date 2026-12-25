using System.Security.Claims;
using Microsoft.AspNetCore.Localization;

namespace Slotter.Localization;

/// <summary>
/// Request culture of signed-in users: their <see cref="Data.ApplicationUser.PreferredCulture"/>. Without one, or signed out, the next
/// providers (culture cookie, Accept-Language) decide.
/// </summary>
public sealed class PreferredCultureProvider : RequestCultureProvider
{
    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        if (httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value is not { } userId
            || httpContext.RequestServices.GetService<PreferredCultures>() is not { } cultures)
        {
            return null;
        }

        return await cultures.GetAsync(userId, httpContext.RequestAborted) is { } culture
            ? new ProviderCultureResult(culture)
            : null;
    }
}
