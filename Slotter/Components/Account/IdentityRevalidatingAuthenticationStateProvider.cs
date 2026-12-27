using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.Components.Account;

// Server-side AuthenticationStateProvider that revalidates the security stamp and the deactivation flag for the connected
// user every minute while an interactive circuit is connected, so deactivated users, and password accounts while local sign-in
// is off, are signed out quickly.
internal sealed class IdentityRevalidatingAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<IdentityOptions> options,
    Slotter.Authentication.SignInModes modes)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override TimeSpan RevalidationInterval => Interval;

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState, CancellationToken cancellationToken)
    {
        // Get the user manager from a new scope to ensure it fetches fresh data
        await using var scope = scopeFactory.CreateAsyncScope();
        if (Slotter.ViewAs.ViewClaims.Read(authenticationState.User) is not null)
        {
            // A view checks the viewer's stamp and its own rules; the next request ends it (ViewEndpoints.ValidatePrincipalAsync).
            return await scope.ServiceProvider.GetRequiredService<Slotter.ViewAs.ViewService>()
                .ValidateAsync(authenticationState.User, cancellationToken) is null;
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await ValidateSecurityStampAsync(userManager, authenticationState.User);
    }

    private async Task<bool> ValidateSecurityStampAsync(UserManager<ApplicationUser> userManager,
        ClaimsPrincipal principal)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null || user.IsDeactivated || (user.LoginMethod == LoginMethod.Password && !modes.LocalSignInAllowed))
        {
            return false;
        }
        else if (!userManager.SupportsUserSecurityStamp)
        {
            return true;
        }
        else
        {
            var principalStamp = principal.FindFirstValue(options.Value.ClaimsIdentity.SecurityStampClaimType);
            var userStamp = await userManager.GetSecurityStampAsync(user);
            return principalStamp == userStamp;
        }
    }
}