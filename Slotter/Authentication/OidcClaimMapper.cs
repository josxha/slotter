using System.Security.Claims;

namespace Slotter.Authentication;

/// <summary>Profile values read from the claims of an OIDC sign-in. Missing or empty claims are <c>null</c>.</summary>
/// <param name="Attributes">Every mapped custom attribute key with its claim value, <c>null</c> if the claim is missing.</param>
public sealed record OidcProfile(string? UserName, string? Email, string? FirstName, string? LastName,
    IReadOnlyDictionary<string, string?> Attributes);

/// <summary>Maps the claims of an OIDC sign-in to profile values using the configured claim names.</summary>
public static class OidcClaimMapper
{
    /// <summary>Standard claim that tells whether the provider verified the email address.</summary>
    public const string EmailVerifiedClaim = "email_verified";

    /// <summary>
    /// Reads the profile from <paramref name="principal"/>. An email the provider marks as not verified
    /// (<c>email_verified</c> = false) is ignored. The user name falls back to the (verified) email.
    /// </summary>
    public static OidcProfile Map(ClaimsPrincipal principal, OidcClaimMapping mapping)
    {
        var emailVerified = Value(principal, EmailVerifiedClaim);
        var email = string.Equals(emailVerified, "false", StringComparison.OrdinalIgnoreCase) ? null : Value(principal, mapping.Email);
        return new OidcProfile(
            Value(principal, mapping.UserName) ?? email,
            email,
            Value(principal, mapping.FirstName),
            Value(principal, mapping.LastName),
            mapping.Attributes.ToDictionary(a => a.Key, a => Value(principal, a.Value)));
    }

    private static string? Value(ClaimsPrincipal principal, string claimType) =>
        string.IsNullOrWhiteSpace(claimType)
            ? null
            : principal.FindAll(claimType).Select(c => c.Value.Trim()).FirstOrDefault(v => v.Length > 0);
}
