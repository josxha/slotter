using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Slotter.Authorization;

public sealed class AdministratorRequirement : IAuthorizationRequirement;

/// <summary>Grants <see cref="AdministratorRequirement"/> to users listed in <see cref="AuthorizationSettings.Administrators"/>.</summary>
public sealed class AdministratorHandler(IOptionsMonitor<AuthorizationSettings> settings)
    : AuthorizationHandler<AdministratorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdministratorRequirement requirement)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var names = new[] { user.Identity.Name, user.FindFirstValue(ClaimTypes.Email) }
                .Where(n => !string.IsNullOrWhiteSpace(n));
            var admins = settings.CurrentValue.Administrators;
            if (names.Any(n => admins.Any(a => string.Equals(a.Trim(), n, StringComparison.OrdinalIgnoreCase))))
            {
                context.Succeed(requirement);
            }
        }

        return Task.CompletedTask;
    }
}
