using System.Security.Claims;

namespace Slotter.Authorization;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Claim with "first last" or, without a name, the user name. Set by <c>SlotterClaimsPrincipalFactory</c>.</summary>
    public const string DisplayNameClaim = "slotter:display_name";

    /// <summary>Name to show for the signed-in user: the display name claim, else the user name.</summary>
    public static string? DisplayName(this ClaimsPrincipal user) => user.FindFirstValue(DisplayNameClaim) ?? user.Identity?.Name;

    /// <summary>Id of the signed-in user; empty for anonymous users.</summary>
    public static string UserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
}
