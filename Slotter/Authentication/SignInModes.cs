using Microsoft.Extensions.Options;
using Slotter.Configuration;

namespace Slotter.Authentication;

/// <summary>Which sign-in methods the configuration offers (local passwords, LDAP, OIDC).</summary>
public sealed class SignInModes(IOptions<AccountOptions> accounts, IOptions<OidcOptions> oidc, LdapAuthenticator ldap)
{
    /// <summary>Passwords stored in Slotter sign users in (<c>Accounts:AllowLocalSignIn</c>).</summary>
    public bool LocalSignInAllowed => accounts.Value.AllowLocalSignIn;

    /// <summary>Visitors may register a local account.</summary>
    public bool RegistrationAllowed => accounts.Value.RegistrationAllowed;

    /// <summary>The sign-in page shows the user name and password form: for local accounts or for the directory.</summary>
    public bool ShowsPasswordForm => LocalSignInAllowed || ldap.IsEnabled;

    /// <summary>OIDC is the only way to sign in, so the sign-in page sends visitors straight to the provider.</summary>
    public bool OidcOnly => oidc.Value.Enabled && !ShowsPasswordForm;
}
