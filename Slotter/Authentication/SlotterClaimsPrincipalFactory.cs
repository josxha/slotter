using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.Authentication;

/// <summary>
/// Adds the display name ("first last", else the user name) as claim <see cref="ClaimsPrincipalExtensions.DisplayNameClaim"/>.
/// The claim is renewed on every sign-in and when the security stamp is validated.
/// </summary>
public sealed class SlotterClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        var name = UserSearch.FullName(user.FirstName, user.LastName) ?? user.UserName;
        if (!string.IsNullOrWhiteSpace(name))
        {
            identity.AddClaim(new Claim(ClaimsPrincipalExtensions.DisplayNameClaim, name));
        }

        return identity;
    }
}
