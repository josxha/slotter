using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Permission names. Each permission is an authorization policy of the same name.</summary>
public static class Permissions
{
    public const string ManageOpeningHours = "ManageOpeningHours";

    public static readonly IReadOnlyList<string> All = [ManageOpeningHours];

    /// <summary>Registers one policy per permission. Interim: every permission requires <see cref="Roles.Administrator"/>.</summary>
    public static AuthorizationBuilder AddPermissionPolicies(this AuthorizationBuilder builder)
    {
        foreach (var permission in All)
        {
            builder.AddPolicy(permission, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Administrator));
        }

        return builder;
    }
}
