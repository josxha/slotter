using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Restricts a page or endpoint to users holding <paramref name="permission"/>.</summary>
public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute(Permissions.Policy(permission));
