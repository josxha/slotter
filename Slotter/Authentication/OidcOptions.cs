namespace Slotter.Authentication;

/// <summary>
/// Sign-in through one OpenID Connect provider, bound from the "Oidc" configuration section.
/// OIDC is disabled unless <see cref="Enabled"/> is true.
/// </summary>
public sealed class OidcOptions
{
    public const string SectionName = "Oidc";

    /// <summary>Authentication scheme and login provider name stored with linked accounts.</summary>
    public const string Scheme = "oidc";

    /// <summary>Path the provider redirects back to; register <c>https://&lt;host&gt;/signin-oidc</c> at the provider.</summary>
    public const string CallbackPath = "/signin-oidc";

    public bool Enabled { get; set; }

    /// <summary>Label of the sign-in button.</summary>
    public string DisplayName { get; set; } = "Organization account";

    /// <summary>Issuer URL; the discovery document is read from <c>{Authority}/.well-known/openid-configuration</c>.</summary>
    public string Authority { get; set; } = "";

    public string ClientId { get; set; } = "";

    /// <summary>Set through the environment variable <c>Oidc__ClientSecret</c> or user secrets, not in the file.</summary>
    public string ClientSecret { get; set; } = "";

    /// <summary>Requested scopes; must contain <c>openid</c>.</summary>
    public List<string> Scopes { get; set; } = [];

    public bool UsePkce { get; set; } = true;

    public bool GetClaimsFromUserInfoEndpoint { get; set; } = true;

    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>Claim names for the synced user properties.</summary>
    public OidcClaimMapping ClaimMapping { get; set; } = new();

    /// <summary>Scopes used when <see cref="Scopes"/> is empty.</summary>
    public static readonly IReadOnlyList<string> DefaultScopes = ["openid", "profile", "email"];

    public IReadOnlyList<string> EffectiveScopes => Scopes.Count == 0 ? DefaultScopes : Scopes;
}

public sealed class OidcClaimMapping
{
    public string UserName { get; set; } = "preferred_username";
    public string Email { get; set; } = "email";
    public string FirstName { get; set; } = "given_name";
    public string LastName { get; set; } = "family_name";

    /// <summary>Custom attribute key (<c>Users:Attributes</c>) → claim name. Mapped values are read-only and synced on sign-in.</summary>
    public Dictionary<string, string> Attributes { get; set; } = [];
}
