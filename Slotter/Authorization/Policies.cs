using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Registers one authorization policy per permission; the policy name is the permission key (<see cref="Permissions"/>).</summary>
public static class Policies
{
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
