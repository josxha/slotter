using System.Security.Claims;

namespace Slotter.Authorization;

/// <summary>Resolves a user's permissions from their roles in the database on every call.</summary>
public interface IPermissionService
{
    Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permission, CancellationToken cancellationToken = default);

    Task<IReadOnlySet<string>> GetPermissionsAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default);
}
