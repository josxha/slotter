using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>
/// Creates the <see cref="Roles.Administrator"/> role and adds it to the accounts in
/// <see cref="AuthorizationSettings.AdministratorEmails"/>. Never removes the role.
/// </summary>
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
                logger.LogError("Creating role {Role} failed: {Errors}", Roles.Administrator, string.Join("; ", created.Errors.Select(e => e.Description)));
                return;
            }
        }

        foreach (var email in settings.Value.AdministratorEmails.Where(e => !string.IsNullOrWhiteSpace(e)))
        {
            var user = await userManager.FindByEmailAsync(email.Trim());
            if (user is null)
            {
                logger.LogWarning("Configured administrator {Email} has no account yet.", email);
                continue;
            }

            if (!await userManager.IsInRoleAsync(user, Roles.Administrator))
            {
                await userManager.AddToRoleAsync(user, Roles.Administrator);
                logger.LogInformation("Added role {Role} to {Email}.", Roles.Administrator, email);
            }
        }
    }

    /// <summary>Runs the seeder in its own scope. Skips silently if the database is not migrated yet.</summary>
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
}
