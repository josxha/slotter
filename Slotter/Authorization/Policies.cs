using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Authorization policy names. Each policy maps to one permission of <see cref="Permissions"/>.</summary>
public static class Policies
{
    public const string ManageRoles = Permissions.ManageRoles;
    public const string ManageOpeningHours = Permissions.ManageOpeningHours;

    public static IServiceCollection AddAppAuthorization(this IServiceCollection services)
    {
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        var builder = services.AddAuthorizationBuilder();
        foreach (var permission in Permissions.All)
        {
            builder.AddPolicy(permission, p => p.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));
        }

        return services;
    }
}
