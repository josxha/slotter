using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Slotter.Authorization;

namespace Slotter.ViewAs;

/// <summary>
/// The view of the current request or circuit (scoped). Reads the principal from the circuit's authentication state, else from the
/// HTTP request; background work has neither and so never runs in a view.
/// </summary>
public sealed class CurrentView(IServiceProvider services, IHttpContextAccessor http)
{
    /// <summary>The current principal; null in background work.</summary>
    public async Task<ClaimsPrincipal?> PrincipalAsync()
    {
        if (services.GetService<AuthenticationStateProvider>() is { } provider)
        {
            try
            {
                return (await provider.GetAuthenticationStateAsync()).User;
            }
            catch (InvalidOperationException)
            {
                // Not set: an HTTP endpoint or background work outside component rendering.
            }
        }

        return http.HttpContext?.User;
    }

    /// <summary>The active view, or null.</summary>
    public async Task<ActiveView?> GetAsync() => ViewClaims.Read(await PrincipalAsync());

    /// <summary>
    /// The roles <paramref name="userId"/> holds in a view as roles: the selected roles and <see cref="BuiltInRoles.SignedInUsersId"/>.
    /// Null if no view as roles is active or <paramref name="userId"/> is not the viewer, so checks of other users stay unchanged.
    /// </summary>
    public async Task<IReadOnlySet<string>?> RoleIdsForAsync(string userId)
    {
        var view = await GetAsync();
        return view is { IsUserView: false } && view.ViewerId == userId
            ? view.RoleIds.Append(BuiltInRoles.SignedInUsersId).ToHashSet()
            : null;
    }
}
