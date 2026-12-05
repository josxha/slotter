namespace Slotter.Data;

/// <summary>How a user authenticates. Stored as text in the database.</summary>
public enum LoginMethod
{
    /// <summary>Local account with a password stored in Slotter.</summary>
    Password,

    /// <summary>Directory account; the password is checked against LDAP and the profile is synced on each sign-in.</summary>
    Ldap,

    /// <summary>OpenID Connect account; linked by the provider's subject, profile synced from claims on each sign-in.</summary>
    Oidc
}
