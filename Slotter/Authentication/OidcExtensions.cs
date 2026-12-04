using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Slotter.Components.Account.Pages;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Authentication;

public static class OidcExtensions
{
    /// <summary>
    /// Registers the authentication scheme <see cref="OidcOptions.Scheme"/> when <c>Oidc:Enabled</c> is true.
    /// Settings are validated on startup by <c>AddAppSettings</c>.
    /// </summary>
    public static IServiceCollection AddOidcSignIn(this IServiceCollection services, IConfiguration configuration)
    {
        var oidc = configuration.GetSection(OidcOptions.SectionName).Get<OidcOptions>() ?? new OidcOptions();
        if (!oidc.Enabled)
        {
            return services;
        }

        services.AddAuthentication().AddOpenIdConnect(OidcOptions.Scheme, oidc.DisplayName, options =>
        {
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.Authority = oidc.Authority;
            options.ClientId = oidc.ClientId;
            options.ClientSecret = string.IsNullOrEmpty(oidc.ClientSecret) ? null : oidc.ClientSecret;
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = oidc.UsePkce;
            options.GetClaimsFromUserInfoEndpoint = oidc.GetClaimsFromUserInfoEndpoint;
            options.RequireHttpsMetadata = oidc.RequireHttpsMetadata;
            options.CallbackPath = OidcOptions.CallbackPath;
            options.SaveTokens = false;
            // Keep the provider's claim names so they match Oidc:ClaimMapping.
            options.MapInboundClaims = false;
            options.Scope.Clear();
            foreach (var scope in oidc.EffectiveScopes)
            {
                options.Scope.Add(scope);
            }

            options.Events.OnRemoteFailure = OnRemoteFailureAsync;
        });

        return services;
    }

    /// <summary>
    /// Error response from the provider or a failed callback: back to the login page with a message.
    /// The provider's error text goes to the technical log only.
    /// </summary>
    public static async Task OnRemoteFailureAsync(RemoteFailureContext context)
    {
        var services = context.HttpContext.RequestServices;
        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(OidcExtensions))
            .LogWarning(context.Failure, "OIDC sign-in failed at the provider.");

        var signIn = (SlotterSignInManager)services.GetRequiredService<SignInManager<ApplicationUser>>();
        await signIn.RecordSignInFailedAsync(null, SignInMethods.Oidc, SignInFailureReasons.ProviderError);

        // Query parameter instead of the status cookie: SameSite=Strict cookies may be dropped after a cross-site redirect.
        context.Response.Redirect(
            $"{context.Request.PathBase}/account/login?{Login.ErrorParameter}={SignInFailureReasons.ProviderError}");
        context.HandleResponse();
    }
}
