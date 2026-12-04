using System.Security.Claims;

namespace Slotter.Authentication;

/// <summary>Profile values read from the claims of an OIDC sign-in. Missing or empty claims are <c>null</c>.</summary>
public sealed record OidcProfile(string Subject, string? UserName, string? Email, string? FirstName, string? LastName);

/// <summary>Maps the claims of an OIDC sign-in to profile values using the configured claim names.</summary>
public static class OidcClaimMapper
{
    /// <summary>Claim that holds the provider's subject identifier.</summary>
    public const string SubjectClaim = "sub";

    /// <summary>
    /// Reads the profile from <paramref name="principal"/>. The user name falls back to the email claim.
    /// Returns <c>null</c> if there is no subject.
    /// </summary>
    public static OidcProfile? Map(ClaimsPrincipal principal, OidcClaimMapping mapping)
    {
        var subject = Value(principal, SubjectClaim) ?? Value(principal, ClaimTypes.NameIdentifier);
        if (subject is null)
        {
            return null;
        }

        var email = Value(principal, mapping.Email);
        return new OidcProfile(
            subject,
            Value(principal, mapping.UserName) ?? email,
            email,
            Value(principal, mapping.FirstName),
            Value(principal, mapping.LastName));
    }

    private static string? Value(ClaimsPrincipal principal, string claimType) =>
        string.IsNullOrWhiteSpace(claimType)
            ? null
            : principal.FindAll(claimType).Select(c => c.Value.Trim()).FirstOrDefault(v => v.Length > 0);
}
