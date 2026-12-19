using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.Extensions.Options;
using Slotter.Configuration;

namespace Slotter.Components.Account;

/// <summary>
/// Redirects requests to the self-registration pages to the sign-in page while <see cref="AccountOptions.AllowRegistration"/> is
/// false. Decides by the page routing selected, so every URL variant of the pages is covered, and runs before the page, so a posted
/// form is never handled.
/// </summary>
public sealed class RegistrationGateMiddleware(RequestDelegate next, IOptions<AccountOptions> options)
{
    private static readonly Type[] RegistrationPages = [typeof(Pages.Register), typeof(Pages.ResendEmailConfirmation)];

    public Task InvokeAsync(HttpContext context)
    {
        if (!options.Value.AllowRegistration
            && context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type is { } page
            && RegistrationPages.Contains(page))
        {
            context.Response.Redirect($"{context.Request.PathBase}/account/login");
            return Task.CompletedTask;
        }

        return next(context);
    }
}
