using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Authorization policy names. Each policy maps to one permission.</summary>
public static class Policies
{
    public const string ManageOpeningHours = "ManageOpeningHours";

    public static IServiceCollection AddAppAuthorization(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthorizationSettings>(configuration.GetSection(AuthorizationSettings.SectionName));
        services.AddSingleton<IAuthorizationHandler, AdministratorHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(ManageOpeningHours, p => p.RequireAuthenticatedUser().AddRequirements(new AdministratorRequirement()));
        return services;
    }
}

/// <summary>The "Authorization" section.</summary>
public sealed class AuthorizationSettings
{
    public const string SectionName = "Authorization";

    /// <summary>User names of administrators (local accounts: the email used at registration; LDAP: the directory user id). Administrators hold all permissions until role management exists.</summary>
    public List<string> Administrators { get; set; } = [];
}
