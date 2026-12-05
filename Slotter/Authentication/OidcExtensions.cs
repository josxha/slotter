using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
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

        services.AddAuthentication().AddOpenIdConnect(OidcOptions.Scheme, oidc.DisplayName, _ => { });
        // Configure the handler from the validated options instance, not from a second binding.
        services.AddOptions<OpenIdConnectOptions>(OidcOptions.Scheme).Configure<IOptions<OidcOptions>>((options, settings) =>
        {
            var o = settings.Value;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.Authority = o.Authority;
            options.ClientId = o.ClientId;
            options.ClientSecret = string.IsNullOrEmpty(o.ClientSecret) ? null : o.ClientSecret;
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = o.UsePkce;
            options.GetClaimsFromUserInfoEndpoint = o.GetClaimsFromUserInfoEndpoint;
            options.RequireHttpsMetadata = o.RequireHttpsMetadata;
            options.CallbackPath = OidcOptions.CallbackPath;
            options.SaveTokens = false;
            // Keep the provider's claim names so they match Oidc:ClaimMapping.
            options.MapInboundClaims = false;
            options.Scope.Clear();
            foreach (var scope in o.EffectiveScopes)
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
        var query = new Dictionary<string, string?> { [Login.ErrorParameter] = SignInFailureReasons.ProviderError };
        if (ReturnUrlOf(context.Properties) is { Length: > 0 } returnUrl)
        {
            query["ReturnUrl"] = returnUrl;
        }

        context.Response.Redirect(QueryHelpers.AddQueryString($"{context.Request.PathBase}/account/login", query));
        context.HandleResponse();
    }

    /// <summary><c>ReturnUrl</c> of the callback URL set by <c>perform-external-login</c>; the login page validates it.</summary>
    private static string? ReturnUrlOf(AuthenticationProperties? properties)
    {
        var redirect = properties?.RedirectUri;
        var queryStart = redirect?.IndexOf('?') ?? -1;
        return queryStart < 0 ? null
            : QueryHelpers.ParseQuery(redirect![queryStart..]).TryGetValue("ReturnUrl", out var value) ? value.ToString() : null;
    }
}
