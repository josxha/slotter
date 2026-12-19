using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Primitives;
using Slotter.Components.Account.Pages;
using Slotter.Data;

namespace Slotter.Components.Account;

/// <summary>Starts sign-in at an external provider; the callback page validates the return URL.</summary>
public static class ExternalSignIn
{
    /// <summary>Challenge properties that return to <c>/account/external-login</c> with <paramref name="returnUrl"/>.</summary>
    public static AuthenticationProperties Properties(HttpContext context, SignInManager<ApplicationUser> signInManager, string provider, string? returnUrl)
    {
        IEnumerable<KeyValuePair<string, StringValues>> query =
        [
            new("ReturnUrl", returnUrl ?? ""),
            new("Action", ExternalLogin.LoginCallbackAction)
        ];

        var redirectUrl = UriHelper.BuildRelative(context.Request.PathBase, "/account/external-login", QueryString.Create(query));
        return signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
    }
}
