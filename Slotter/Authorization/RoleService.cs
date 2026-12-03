using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

public sealed record RoleSummary(string Id, string Name, bool IsBuiltIn, int MemberCount, IReadOnlyList<string> Permissions);

public sealed record RoleMember(string UserId, string UserName, string? FullName, string? Email);

public sealed record RoleDetails(string Id, string Name, bool IsBuiltIn, IReadOnlyList<string> Permissions, IReadOnlyList<RoleMember> Members);

/// <summary>Outcome of a change. <see cref="Errors"/> holds <see cref="RoleIssueCodes"/>; empty = success.</summary>
public sealed record RoleResult(IReadOnlyList<string> Errors, string? Id = null)
{
    public bool Succeeded => Errors.Count == 0;

    public static RoleResult Ok(string? id = null) => new([], id);

    public static RoleResult Fail(string code) => new([code]);
}

/// <summary>
/// Manages roles, their permissions and members. Every method requires <see cref="Permissions.ManageRoles"/>
/// for the acting user; changes are logged. Membership of <see cref="Roles.Administrator"/> can only be changed
/// by administrators.
/// </summary>
public sealed class RoleService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissionStore,
    ILookupNormalizer normalizer,
    ILogger<RoleService> logger)
{
    public const int SearchMinLength = 2;
    public const int SearchMaxResults = 20;

    /// <summary>All roles, <see cref="Roles.Administrator"/> first, then by name.</summary>
    public async Task<List<RoleSummary>> GetAllAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking()
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.NormalizedName,
                Members = db.UserRoles.Count(ur => ur.RoleId == r.Id),
                Permissions = db.RoleClaims.Where(c => c.RoleId == r.Id && c.ClaimType == Permissions.ClaimType).Select(c => c.ClaimValue).ToList(),
            })
            .ToListAsync(ct);

        return roles
            .Select(r => new RoleSummary(r.Id, r.Name ?? "", RoleRules.IsBuiltIn(r.NormalizedName), r.Members,
                RoleRules.IsBuiltIn(r.NormalizedName) ? Permissions.All : RoleRules.FilterPermissions(r.Permissions)))
            .OrderByDescending(r => r.IsBuiltIn)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>One role with permissions and members (sorted by user name), or null.</summary>
    public async Task<RoleDetails?> GetAsync(ClaimsPrincipal actor, string id, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return null;
        }

        var builtIn = RoleRules.IsBuiltIn(role.NormalizedName);
        var permissions = builtIn
            ? Permissions.All
            : RoleRules.FilterPermissions(await db.RoleClaims
                .Where(c => c.RoleId == id && c.ClaimType == Permissions.ClaimType).Select(c => c.ClaimValue).ToListAsync(ct));
        var members = await db.UserRoles.Where(ur => ur.RoleId == id)
            .Join(db.Users, ur => ur.UserId, u => u.Id, (_, u) => u)
            .OrderBy(u => u.UserName)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName, u.Email })
            .ToListAsync(ct);

        return new RoleDetails(role.Id, role.Name ?? "", builtIn, permissions,
            members.Select(m => new RoleMember(m.Id, m.UserName ?? "", FullName(m.FirstName, m.LastName), m.Email)).ToList());
    }

    /// <summary>Creates (<paramref name="id"/> null) or updates a role's name and permissions.</summary>
    public async Task<RoleResult> SaveAsync(ClaimsPrincipal actor, string? id, string name, IEnumerable<string> permissions, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        name = RoleRules.NormalizeName(name);
        if (RoleRules.ValidateName(name) is { } nameIssue)
        {
            return RoleResult.Fail(nameIssue);
        }

        var normalized = normalizer.NormalizeName(name);
        var selected = RoleRules.FilterPermissions(permissions);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        IdentityRole? role = null;
        if (id is not null)
        {
            role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (role is null)
            {
                return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
            }

            if (RoleRules.IsBuiltIn(role.NormalizedName))
            {
                return RoleResult.Fail(RoleIssueCodes.BuiltInRole);
            }
        }

        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized && r.Id != id, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NameInUse);
        }

        var oldName = role?.Name;
        if (role is null)
        {
            role = new IdentityRole(name) { Id = Guid.NewGuid().ToString(), NormalizedName = normalized };
            db.Roles.Add(role);
        }
        else
        {
            role.Name = name;
            role.NormalizedName = normalized;
            role.ConcurrencyStamp = Guid.NewGuid().ToString();
        }

        var existing = id is null
            ? []
            : await db.RoleClaims.Where(c => c.RoleId == id && c.ClaimType == Permissions.ClaimType).ToListAsync(ct);
        var oldPermissions = RoleRules.FilterPermissions(existing.Select(c => c.ClaimValue));
        db.RoleClaims.RemoveRange(existing.Where(c => !selected.Contains(c.ClaimValue ?? "")));
        foreach (var permission in selected.Except(oldPermissions))
        {
            db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = Permissions.ClaimType, ClaimValue = permission });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (id is null)
        {
            logger.LogInformation("{Actor} created role {Role} with permissions {Permissions}.", Actor(actor), name, Join(selected));
        }
        else
        {
            if (oldName != name)
            {
                logger.LogInformation("{Actor} renamed role {OldRole} to {Role}.", Actor(actor), oldName, name);
            }

            foreach (var added in selected.Except(oldPermissions))
            {
                logger.LogInformation("{Actor} added permission {Permission} to role {Role}.", Actor(actor), added, name);
            }

            foreach (var removed in oldPermissions.Except(selected))
            {
                logger.LogInformation("{Actor} removed permission {Permission} from role {Role}.", Actor(actor), removed, name);
            }
        }

        return RoleResult.Ok(role.Id);
    }

    /// <summary>Deletes a role and its assignments. <see cref="Roles.Administrator"/> cannot be deleted.</summary>
    public async Task<RoleResult> DeleteAsync(ClaimsPrincipal actor, string id, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
        }

        if (RoleRules.IsBuiltIn(role.NormalizedName))
        {
            return RoleResult.Fail(RoleIssueCodes.BuiltInRole);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var members = await db.UserRoles.Where(ur => ur.RoleId == id).ExecuteDeleteAsync(ct);
        await db.RoleClaims.Where(c => c.RoleId == id).ExecuteDeleteAsync(ct);
        await db.Roles.Where(r => r.Id == id).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation("{Actor} deleted role {Role} with {Members} members.", Actor(actor), role.Name, members);
        return RoleResult.Ok();
    }

    /// <summary>
    /// Users matching <paramref name="term"/> in user name, first name, last name, email or "first last",
    /// excluding members of the role. Empty for terms shorter than <see cref="SearchMinLength"/>.
    /// Case-insensitive for all letters: <see cref="SqliteFunctions"/> makes <c>lower()</c> Unicode-aware.
    /// </summary>
    public async Task<List<RoleMember>> SearchUsersAsync(ClaimsPrincipal actor, string roleId, string? term, CancellationToken ct = default)
    {
        term = (term ?? "").Trim().ToLowerInvariant();
        if (term.Length < SearchMinLength || !await IsPermittedAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var users = await db.Users.AsNoTracking()
            .Where(u => !db.UserRoles.Any(ur => ur.RoleId == roleId && ur.UserId == u.Id))
            .Where(u => (u.UserName ?? "").ToLower().Contains(term)
                        || (u.Email ?? "").ToLower().Contains(term)
                        || ((u.FirstName ?? "") + " " + (u.LastName ?? "")).ToLower().Contains(term))
            .OrderBy(u => u.UserName)
            .Take(SearchMaxResults)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName, u.Email })
            .ToListAsync(ct);
        return users.Select(u => new RoleMember(u.Id, u.UserName ?? "", FullName(u.FirstName, u.LastName), u.Email)).ToList();
    }

    public async Task<RoleResult> AddMemberAsync(ClaimsPrincipal actor, string roleId, string userId, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, ct);
        if (role is null)
        {
            return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
        }

        if (RoleRules.IsBuiltIn(role.NormalizedName) && !await IsAdministratorAsync(actor, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.AdministratorsOnly);
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return RoleResult.Fail(RoleIssueCodes.UserNotFound);
        }

        if (await db.UserRoles.AnyAsync(ur => ur.RoleId == roleId && ur.UserId == userId, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.AlreadyMember);
        }

        db.UserRoles.Add(new IdentityUserRole<string> { RoleId = roleId, UserId = userId });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("{Actor} added {User} to role {Role}.", Actor(actor), user.UserName, role.Name);
        return RoleResult.Ok();
    }

    /// <summary>Removes a member. Rejects removing the last member of <see cref="Roles.Administrator"/>.</summary>
    public async Task<RoleResult> RemoveMemberAsync(ClaimsPrincipal actor, string roleId, string userId, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, ct);
        if (role is null)
        {
            return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
        }

        if (RoleRules.IsBuiltIn(role.NormalizedName) && !await IsAdministratorAsync(actor, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.AdministratorsOnly);
        }

        var userName = await db.Users.Where(u => u.Id == userId).Select(u => u.UserName).FirstOrDefaultAsync(ct);

        // BEGIN IMMEDIATE (Microsoft.Data.Sqlite default) takes the write lock, so concurrent removals are serialized.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var removed = await db.UserRoles.Where(ur => ur.RoleId == roleId && ur.UserId == userId).ExecuteDeleteAsync(ct);
        if (removed == 0)
        {
            return RoleResult.Ok();
        }

        if (RoleRules.IsBuiltIn(role.NormalizedName) && !await db.UserRoles.AnyAsync(ur => ur.RoleId == roleId, ct))
        {
            await tx.RollbackAsync(ct);
            return RoleResult.Fail(RoleIssueCodes.LastAdministrator);
        }

        await tx.CommitAsync(ct);
        logger.LogInformation("{Actor} removed {User} from role {Role}.", Actor(actor), userName, role.Name);
        return RoleResult.Ok();
    }

    private async Task<bool> IsPermittedAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissionStore.HasPermissionAsync(userId, Permissions.ManageRoles, ct);

    /// <summary>True if the acting user is a member of <see cref="Roles.Administrator"/>.</summary>
    public async Task<bool> IsAdministratorAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId && await permissionStore.IsAdministratorAsync(userId, ct);

    private static string Actor(ClaimsPrincipal actor) => actor.Identity?.Name ?? actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? "?";

    private static string Join(IEnumerable<string> values) => string.Join(", ", values);

    private static string? FullName(string? first, string? last) =>
        string.Join(' ', new[] { first, last }.Where(s => !string.IsNullOrWhiteSpace(s))) is { Length: > 0 } full ? full : null;
}
