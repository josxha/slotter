using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

public static class AuthorizationExtensions
{
    /// <summary>Registers permission-based authorization (<c>Permission:&lt;name&gt;</c> policies) and role administration.</summary>
    public static IServiceCollection AddPermissionAuthorization(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RbacOptions>().Bind(configuration.GetSection(RbacOptions.SectionName));

        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IPermissionService, PermissionService>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<RoleManagementService>();
        services.AddScoped<RbacSeeder>();

        return services;
    }

    /// <summary>Runs <see cref="RbacSeeder"/> once at startup.</summary>
    public static async Task SeedRbacAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RbacSeeder>().SeedAsync();
    }
}
