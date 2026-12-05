using System.Security.Claims;

namespace Slotter.Authorization;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id of the signed-in user; empty for anonymous users.</summary>
    public static string UserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
}
