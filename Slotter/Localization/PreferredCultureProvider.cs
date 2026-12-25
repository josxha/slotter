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

/// <summary>
/// Gives signed-in accounts without a preferred culture the culture of the current request (e.g. remembered sessions of accounts
/// that existed before preferred cultures). Runs after request localization.
/// </summary>
public sealed class PreferredCultureMiddleware(RequestDelegate next, ILogger<PreferredCultureMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, PreferredCultures cultures)
    {
        if (context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value is { } userId)
        {
            try
            {
                await cultures.EnsureAsync(userId, System.Globalization.CultureInfo.CurrentUICulture, context.RequestAborted);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Must not break requests; the next request tries again.
                logger.LogWarning(e, "Could not set the preferred culture of account {UserId}.", userId);
            }
        }

        await next(context);
    }
}
