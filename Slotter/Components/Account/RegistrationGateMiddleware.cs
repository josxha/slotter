using Microsoft.Extensions.Options;
using Slotter.Configuration;

namespace Slotter.Components.Account;

/// <summary>
/// Redirects requests to the self-registration pages to the sign-in page while <see cref="AccountOptions.AllowRegistration"/> is
/// false. Runs before the pages, so a posted form is never handled.
/// </summary>
public sealed class RegistrationGateMiddleware(RequestDelegate next, IOptions<AccountOptions> options)
{
    private static readonly PathString[] Paths = ["/account/register", "/account/resend-email-confirmation"];

    public Task InvokeAsync(HttpContext context)
    {
        if (!options.Value.AllowRegistration && Paths.Any(p => context.Request.Path.Equals(p, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.Redirect($"{context.Request.PathBase}/account/login");
            return Task.CompletedTask;
        }

        return next(context);
    }
}
