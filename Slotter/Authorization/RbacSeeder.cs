using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>
/// Startup step that writes the permission catalog to the database, keeps the <see cref="RbacDefaults.AdminRole"/>
/// role complete and adds the configured admin users to it. Safe to run on every start.
/// </summary>
public sealed class RbacSeeder(
    ApplicationDbContext db,
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<RbacOptions> options,
    ILogger<RbacSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (pending.Count > 0)
        {
            logger.LogWarning("Skipping role and permission seeding: {Count} pending migration(s) ({Migrations}). " +
                              "Apply them and restart.", pending.Count, string.Join(", ", pending));
            return;
        }

        await SyncPermissionCatalogAsync(cancellationToken);
        var adminRole = await EnsureAdminRoleAsync();
        await GrantAllPermissionsAsync(adminRole, cancellationToken);
        await AddConfiguredAdminsAsync();
    }

    private async Task SyncPermissionCatalogAsync(CancellationToken cancellationToken)
    {
        var existing = await db.Permissions.ToListAsync(cancellationToken);

        foreach (var name in Permissions.All.Except(existing.Select(p => p.Name)))
        {
            db.Permissions.Add(new Permission { Name = name });
            logger.LogInformation("Added permission {Permission}.", name);
        }

        // Permissions removed from the catalog lose their assignments too (cascade).
        foreach (var stale in existing.Where(p => !Permissions.All.Contains(p.Name)))
        {
            db.Permissions.Remove(stale);
            logger.LogWarning("Removed permission {Permission}, which is no longer in the catalog.", stale.Name);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<IdentityRole> EnsureAdminRoleAsync()
    {
        var role = await roleManager.FindByNameAsync(RbacDefaults.AdminRole);
        if (role is not null)
        {
            return role;
        }

        role = new IdentityRole(RbacDefaults.AdminRole);
        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Could not create the {RbacDefaults.AdminRole} role: " +
                                                string.Join(", ", result.Errors.Select(e => e.Description)));
        }

        logger.LogInformation("Created role {Role}.", RbacDefaults.AdminRole);
        return role;
    }

    private async Task GrantAllPermissionsAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        var missing = await db.Permissions
            .Where(p => !db.RolePermissions.Any(rp => rp.RoleId == role.Id && rp.PermissionId == p.Id))
            .ToListAsync(cancellationToken);

        foreach (var permission in missing)
        {
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
            logger.LogInformation("Granted {Permission} to role {Role}.", permission.Name, role.Name);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task AddConfiguredAdminsAsync()
    {
        foreach (var entry in options.Value.AdminUsers.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()))
        {
            var user = await userManager.FindByNameAsync(entry) ?? await userManager.FindByEmailAsync(entry);
            if (user is null)
            {
                logger.LogInformation("Configured admin {User} does not exist yet; retrying on the next start.", entry);
                continue;
            }

            if (await userManager.IsInRoleAsync(user, RbacDefaults.AdminRole))
            {
                continue;
            }

            var result = await userManager.AddToRoleAsync(user, RbacDefaults.AdminRole);
            if (result.Succeeded)
            {
                logger.LogInformation("Audit: added user {User} to role {Role} from configuration.", user.UserName,
                    RbacDefaults.AdminRole);
            }
            else
            {
                logger.LogError("Could not add {User} to role {Role}: {Errors}", user.UserName, RbacDefaults.AdminRole,
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}
