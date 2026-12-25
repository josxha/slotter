using System.Globalization;
using System.Security.Claims;

namespace Slotter.Localization;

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
                await cultures.EnsureAsync(userId, CultureInfo.CurrentUICulture, context.RequestAborted);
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
