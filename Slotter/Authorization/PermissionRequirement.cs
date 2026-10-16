using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Requires the current user to hold <see cref="Permission"/> through one of their roles.</summary>
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;
