using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>
/// Creates the <see cref="Roles.Administrator"/> role and adds it to the accounts in
/// <see cref="AuthorizationSettings.Administrators"/>. Never removes the role.
/// </summary>
/// <remarks>
/// An account matches only if user name and login method match. Local (password) accounts
/// additionally need a confirmed email address.
/// </remarks>
public sealed class AdministratorSeeder(
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<AuthorizationSettings> settings,
    ILogger<AdministratorSeeder> logger)
{
    public async Task SeedAsync()
    {
        if (!await roleManager.RoleExistsAsync(Roles.Administrator))
        {
            var created = await roleManager.CreateAsync(new IdentityRole(Roles.Administrator));
            if (!created.Succeeded)
            {
                logger.LogError("Creating role {Role} failed: {Errors}", Roles.Administrator, Describe(created));
                return;
            }
        }

        foreach (var account in settings.Value.Administrators.Where(a => !string.IsNullOrWhiteSpace(a.UserName)))
        {
            var userName = account.UserName.Trim();
            var user = await userManager.FindByNameAsync(userName);
            if (user is null)
            {
                logger.LogWarning("Configured administrator {UserName} has no account yet.", userName);
                continue;
            }

            if (user.LoginMethod != account.LoginMethod)
            {
                logger.LogWarning("Configured administrator {UserName} expects login method {Expected}, account has {Actual}; skipped.",
                    userName, account.LoginMethod, user.LoginMethod);
                continue;
            }

            if (user.LoginMethod == LoginMethod.Password && !user.EmailConfirmed)
            {
                logger.LogWarning("Configured administrator {UserName} has no confirmed email; skipped.", userName);
                continue;
            }

            if (await userManager.IsInRoleAsync(user, Roles.Administrator))
            {
                continue;
            }

            var added = await userManager.AddToRoleAsync(user, Roles.Administrator);
            if (added.Succeeded)
            {
                logger.LogInformation("Added role {Role} to {UserName}.", Roles.Administrator, userName);
            }
            else
            {
                logger.LogError("Adding role {Role} to {UserName} failed: {Errors}", Roles.Administrator, userName, Describe(added));
            }
        }
    }

    /// <summary>Runs the seeder in its own scope. Skips if the database is not migrated yet.</summary>
    public static async Task RunAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            scope.ServiceProvider.GetRequiredService<ILogger<AdministratorSeeder>>()
                .LogWarning("Database has pending migrations; administrator seeding skipped.");
            return;
        }

        await scope.ServiceProvider.GetRequiredService<AdministratorSeeder>().SeedAsync();
    }

    private static string Describe(IdentityResult result) => string.Join("; ", result.Errors.Select(e => e.Description));
}
