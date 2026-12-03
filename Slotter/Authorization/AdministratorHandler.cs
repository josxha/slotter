using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Slotter.Authorization;

public sealed class AdministratorRequirement : IAuthorizationRequirement;

/// <summary>Grants <see cref="AdministratorRequirement"/> to users whose user name is listed in <see cref="AuthorizationSettings.Administrators"/>.</summary>
/// <remarks>Only the user name counts: it is unique, while the email claim is not verified and not unique (anyone can
/// register a local account with an administrator's email address).</remarks>
public sealed class AdministratorHandler(IOptionsMonitor<AuthorizationSettings> settings)
    : AuthorizationHandler<AdministratorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdministratorRequirement requirement)
    {
        var name = context.User.Identity is { IsAuthenticated: true } identity ? identity.Name : null;
        if (!string.IsNullOrWhiteSpace(name)
            && settings.CurrentValue.Administrators.Any(a => string.Equals(a.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
