using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Common;

namespace Slotter.Roles;

public sealed record RoleSummary(
    string Id,
    string Name,
    string? Description,
    bool IsSystem,
    string? ConcurrencyStamp,
    IReadOnlyList<string> Permissions,
    int UserCount);

public sealed record UserSummary(
    string Id,
    string UserName,
    string? Email,
    string? FirstName,
    string? LastName,
    IReadOnlyList<string> RoleIds)
{
    public string DisplayName => string.IsNullOrWhiteSpace($"{FirstName}{LastName}")
        ? UserName
        : $"{FirstName} {LastName} ({UserName})".Trim();
}

public sealed record UserSearchResult(IReadOnlyList<UserSummary> Users, int Total);

/// <summary>Result of a command: an error message key, or success with the affected role id.</summary>
public sealed class RoleResult
{
    public string? Id { get; init; }
    public List<Message> Errors { get; init; } = [];
    public bool Succeeded => Errors.Count == 0;

    public static RoleResult Ok(string? id = null) => new() { Id = id };
    public static RoleResult Fail(string key, params object[] args) => new() { Errors = [new Message(key, args)] };
}

/// <summary>Roles, their permissions and assignments. Every method requires <see cref="Permissions.ManageRoles"/> (FR-010):
/// commands return <c>Roles_Error_AccessDenied</c>, queries throw <see cref="UnauthorizedAccessException"/>.
/// "Manage roles" grants full administration: holders may also change the members of "Administrator" (spec 002, FR-005a).</summary>
public sealed class RoleService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IAuthorizationService authorizationService)
{
    public const int SearchLimit = 50;

    public async Task<bool> CanManageAsync(ClaimsPrincipal user) =>
        (await authorizationService.AuthorizeAsync(user, Permissions.ManageRoles)).Succeeded;

    public async Task<List<RoleSummary>> ListAsync(ClaimsPrincipal user)
    {
        await EnsureCanManageAsync(user);
        await using var db = await dbFactory.CreateDbContextAsync();
        var roles = await db.Roles.AsNoTracking().ToListAsync();
        var claims = await db.RoleClaims.AsNoTracking()
            .Where(c => c.ClaimType == Permissions.ClaimType)
            .Select(c => new { c.RoleId, c.ClaimValue })
            .ToListAsync();
        var counts = await db.UserRoles.GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);

        return roles
            .Select(r => new RoleSummary(r.Id, r.Name ?? "", r.Description, r.IsSystem, r.ConcurrencyStamp,
                r.IsSystem
                    ? Permissions.All
                    : Permissions.All.Where(p => claims.Any(c => c.RoleId == r.Id && c.ClaimValue == p)).ToList(),
                counts.GetValueOrDefault(r.Id)))
            .OrderBy(r => !r.IsSystem)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<RoleResult> SaveAsync(ClaimsPrincipal user, RoleInput input)
    {
        if (!await CanManageAsync(user))
        {
            return AccessDenied();
        }

        var name = input.Name.Trim();
        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        if (name.Length == 0)
        {
            return RoleResult.Fail("Roles_Error_NameRequired");
        }

        if (name.Length > RoleInput.NameMaxLength)
        {
            return RoleResult.Fail("Roles_Error_NameTooLong", RoleInput.NameMaxLength);
        }

        if (description?.Length > RoleInput.DescriptionMaxLength)
        {
            return RoleResult.Fail("Roles_Error_DescriptionTooLong", RoleInput.DescriptionMaxLength);
        }

        var normalized = Normalize(name);
        await using var db = await dbFactory.CreateDbContextAsync();
        var existing = await db.Roles.Where(r => r.Id != input.Id && r.NormalizedName == normalized).Select(r => r.Name).FirstOrDefaultAsync();
        if (existing is not null)
        {
            return RoleResult.Fail("Roles_Error_NameInUse", existing);
        }

        ApplicationRole role;
        if (input.Id is { } id)
        {
            var found = await db.Roles.SingleOrDefaultAsync(r => r.Id == id);
            if (found is null)
            {
                return RoleResult.Fail("Roles_Error_NotFound");
            }

            if (found.IsSystem)
            {
                return RoleResult.Fail("Roles_Error_SystemRole");
            }

            role = found;
            // Compare against the stamp the editor started from (FR-015).
            db.Entry(role).Property(r => r.ConcurrencyStamp).OriginalValue = input.ConcurrencyStamp;
            db.RoleClaims.RemoveRange(await db.RoleClaims.Where(c => c.RoleId == id && c.ClaimType == Permissions.ClaimType).ToListAsync());
        }
        else
        {
            role = new ApplicationRole();
            db.Roles.Add(role);
        }

        role.Name = name;
        role.NormalizedName = normalized;
        role.Description = description;
        role.ConcurrencyStamp = Guid.NewGuid().ToString();
        foreach (var permission in Permissions.All.Where(input.Permissions.Contains))
        {
            db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = Permissions.ClaimType, ClaimValue = permission });
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoleResult.Fail("Roles_Error_Conflict");
        }
        catch (DbUpdateException)
        {
            // Unique name index or deleted role: another user changed data in the meantime.
            await using var check = await dbFactory.CreateDbContextAsync();
            if (await check.Roles.AnyAsync(r => r.Id != input.Id && r.NormalizedName == normalized))
            {
                return RoleResult.Fail("Roles_Error_NameInUse", name);
            }

            return RoleResult.Fail("Roles_Error_Conflict");
        }

        return RoleResult.Ok(role.Id);
    }

    /// <param name="expectedMembers">Number of members shown in the confirmation; null skips the check.</param>
    public async Task<RoleResult> DeleteAsync(ClaimsPrincipal user, string roleId, int? expectedMembers = null)
    {
        if (!await CanManageAsync(user))
        {
            return AccessDenied();
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == roleId);
        if (role is null)
        {
            return RoleResult.Fail("Roles_Error_NotFound");
        }

        if (role.IsSystem)
        {
            return RoleResult.Fail("Roles_Error_SystemRole");
        }

        // The confirmation named the members (FR-013); users assigned since then were not named.
        if (expectedMembers is { } expected && await db.UserRoles.CountAsync(ur => ur.RoleId == roleId) != expected)
        {
            return RoleResult.Fail("Roles_Error_MembersChanged");
        }

        // Role claims and assignments are removed by the cascading foreign keys.
        await db.Roles.Where(r => r.Id == roleId && !r.IsSystem).ExecuteDeleteAsync();
        await transaction.CommitAsync();
        return RoleResult.Ok(roleId);
    }

    /// <summary>Display names of the role's members, sorted.</summary>
    public async Task<List<string>> GetMembersAsync(ClaimsPrincipal user, string roleId)
    {
        await EnsureCanManageAsync(user);
        await using var db = await dbFactory.CreateDbContextAsync();
        var members = await db.UserRoles.Where(ur => ur.RoleId == roleId)
            .Join(db.Users, ur => ur.UserId, u => u.Id, (_, u) => new { u.Id, u.UserName, u.Email, u.FirstName, u.LastName })
            .ToListAsync();
        return members
            .Select(u => new UserSummary(u.Id, u.UserName ?? "", u.Email, u.FirstName, u.LastName, []).DisplayName)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Users whose first name, last name, user name or email contain every search term (FR-008).</summary>
    /// <remarks>Filtered in memory: SQLite folds case only for ASCII ("Mül" vs. "mül").</remarks>
    public async Task<UserSearchResult> SearchUsersAsync(ClaimsPrincipal user, string? text)
    {
        await EnsureCanManageAsync(user);
        await using var db = await dbFactory.CreateDbContextAsync();
        var users = await db.Users.AsNoTracking()
            .Select(u => new { u.Id, u.UserName, u.Email, u.FirstName, u.LastName })
            .ToListAsync();
        var terms = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var matches = users
            .Where(u => terms.All(t => Contains(u.FirstName, t) || Contains(u.LastName, t) || Contains(u.UserName, t) || Contains(u.Email, t)))
            .OrderBy(u => u.LastName ?? u.UserName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(u => u.FirstName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var page = matches.Take(SearchLimit).ToList();
        var ids = page.Select(u => u.Id).ToList();
        var roles = await db.UserRoles.Where(ur => ids.Contains(ur.UserId)).ToListAsync();

        return new UserSearchResult(
            page.Select(u => new UserSummary(u.Id, u.UserName ?? "", u.Email, u.FirstName, u.LastName,
                roles.Where(r => r.UserId == u.Id).Select(r => r.RoleId).ToList())).ToList(),
            matches.Count);
    }

    public async Task<RoleResult> AddToRoleAsync(ClaimsPrincipal user, string userId, string roleId)
    {
        if (!await CanManageAsync(user))
        {
            return AccessDenied();
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await db.Users.AnyAsync(u => u.Id == userId))
        {
            return RoleResult.Fail("Roles_Error_UserNotFound");
        }

        if (!await db.Roles.AnyAsync(r => r.Id == roleId))
        {
            return RoleResult.Fail("Roles_Error_NotFound");
        }

        if (await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId))
        {
            return RoleResult.Ok(roleId); // already assigned: no change
        }

        db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Assigned concurrently (primary key) or user/role deleted meanwhile (foreign key).
            await using var check = await dbFactory.CreateDbContextAsync();
            return await check.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId)
                ? RoleResult.Ok(roleId)
                : RoleResult.Fail("Roles_Error_Conflict");
        }

        return RoleResult.Ok(roleId);
    }

    public async Task<RoleResult> RemoveFromRoleAsync(ClaimsPrincipal user, string userId, string roleId)
    {
        if (!await CanManageAsync(user))
        {
            return AccessDenied();
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await db.Users.AnyAsync(u => u.Id == userId))
        {
            return RoleResult.Fail("Roles_Error_UserNotFound");
        }

        if (!await db.Roles.AnyAsync(r => r.Id == roleId))
        {
            return RoleResult.Fail("Roles_Error_NotFound");
        }

        // SQLite: BEGIN IMMEDIATE, so two removals cannot both see a second administrator (FR-014).
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (roleId == ApplicationRole.AdministratorId && await IsLastAdministratorAsync(db, userId))
        {
            return RoleResult.Fail("Roles_Error_LastAdministrator");
        }

        await db.UserRoles.Where(ur => ur.UserId == userId && ur.RoleId == roleId).ExecuteDeleteAsync();
        await transaction.CommitAsync();
        return RoleResult.Ok(roleId);
    }

    /// <summary>True if the user is the only member of "Administrator". Used before removing or deleting the user.</summary>
    public static async Task<bool> IsLastAdministratorAsync(ApplicationDbContext db, string userId)
    {
        var members = await db.UserRoles.Where(ur => ur.RoleId == ApplicationRole.AdministratorId)
            .Select(ur => ur.UserId).Take(2).ToListAsync();
        return members is [var only] && only == userId;
    }

    private static RoleResult AccessDenied() => RoleResult.Fail("Roles_Error_AccessDenied");

    private static string Normalize(string name) => name.Trim().ToUpperInvariant();

    private static bool Contains(string? value, string term) =>
        value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;

    private async Task EnsureCanManageAsync(ClaimsPrincipal user)
    {
        if (!await CanManageAsync(user))
        {
            throw new UnauthorizedAccessException("Permission 'Manage roles' required.");
        }
    }
}
