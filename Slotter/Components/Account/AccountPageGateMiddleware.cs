using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.Calendar;
using Slotter.Data;

namespace Slotter.Components.Account;

/// <summary>
/// Gates account pages by the sign-in settings (<see cref="SignInModes"/>):
/// <list type="bullet">
/// <item>registration pages redirect to the sign-in page while registration is not allowed;</item>
/// <item>password reset pages redirect to the sign-in page while local sign-in is off;</item>
/// <item>the calendar subscription page answers 404 while calendar subscriptions are off;</item>
/// <item>a GET of the sign-in page starts the OIDC challenge while OIDC is the only method, unless it shows a sign-in error;</item>
/// <item>account pages and endpoints under <c>/account/manage</c> redirect to a notice while a view is active (view-as).</item>
/// </list>
/// Decides by the page routing selected, so every URL variant of the pages is covered, and runs before the page, so a posted
/// form is never handled.
/// </summary>
public sealed class AccountPageGateMiddleware(RequestDelegate next, SignInModes modes, IOptions<CalendarFeedOptions> calendarFeeds)
{
    private static readonly Type[] RegistrationPages = [typeof(Pages.Register), typeof(Pages.ResendEmailConfirmation)];

    private static readonly Type[] PasswordResetPages =
        [typeof(Pages.ForgotPassword), typeof(Pages.ForgotPasswordConfirmation), typeof(Pages.ResetPassword), typeof(Pages.ResetPasswordConfirmation)];

    public async Task InvokeAsync(HttpContext context, SignInManager<ApplicationUser> signInManager)
    {
        // Account pages and endpoints of a viewed user would allow taking over the account or show its secrets (view-as).
        if (context.Request.Path.StartsWithSegments("/account/manage", StringComparison.OrdinalIgnoreCase)
            && Slotter.ViewAs.ViewClaims.Read(context.User) is not null)
        {
            context.Response.Redirect($"{context.Request.PathBase}/view-as/not-available");
            return;
        }

        if (context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type is not { } page)
        {
            await next(context);
            return;
        }

        if ((!modes.RegistrationAllowed && RegistrationPages.Contains(page))
            || (!modes.LocalSignInAllowed && PasswordResetPages.Contains(page)))
        {
            context.Response.Redirect($"{context.Request.PathBase}/account/login");
            return;
        }

        if (page == typeof(Pages.Manage.CalendarSubscription) && !calendarFeeds.Value.Enabled)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (page == typeof(Pages.Login) && modes.OidcOnly && HttpMethods.IsGet(context.Request.Method)
            && !context.Request.Query.ContainsKey(Pages.Login.ErrorParameter))
        {
            var returnUrl = context.Request.Query["ReturnUrl"].ToString();
            await context.ChallengeAsync(OidcOptions.Scheme, ExternalSignIn.Properties(context, signInManager, OidcOptions.Scheme, returnUrl));
            return;
        }

        await next(context);
    }
}
