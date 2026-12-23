using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>A role that always exists, seeded with the schema. Its name is fixed; it cannot be deleted or copied.</summary>
/// <param name="HoldsAllPermissions">Holds every permission of the catalog; its permissions cannot be changed.</param>
/// <param name="ImplicitMembers">Every signed-in user holds it; no members are stored, added or removed.</param>
public sealed record BuiltInRole(string Id, string Name, string NormalizedName, bool HoldsAllPermissions, bool ImplicitMembers);

/// <summary>The built-in roles. Code identifies them by id, never by name.</summary>
public static class BuiltInRoles
{
    public const string AdministratorId = "b6a1f3c2-0d4e-4f5a-9c8b-7e2d1a3f4b5c";
    public const string SignedInUsersId = "5f0c9e1d-7a2b-4c3e-8d6f-1b9a0e2c4d7f";

    public static readonly BuiltInRole Administrator =
        new(AdministratorId, Roles.Administrator, "ADMINISTRATOR", HoldsAllPermissions: true, ImplicitMembers: false);

    public static readonly BuiltInRole SignedInUsers =
        new(SignedInUsersId, Roles.SignedInUsers, "SIGNED-IN USERS", HoldsAllPermissions: false, ImplicitMembers: true);

    /// <summary>In list order: <see cref="Administrator"/> first.</summary>
    public static readonly IReadOnlyList<BuiltInRole> All = [Administrator, SignedInUsers];

    public static BuiltInRole? Find(string? id) => All.FirstOrDefault(r => r.Id == id);

    public static bool IsBuiltIn(string? id) => Find(id) is not null;

    public static bool HoldsAllPermissions(string? id) => Find(id)?.HoldsAllPermissions == true;

    public static bool HasImplicitMembers(string? id) => Find(id)?.ImplicitMembers == true;

    /// <summary>Position in the role list: built-in roles first in <see cref="All"/> order, then the others.</summary>
    public static int ListOrder(string? id)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (All[i].Id == id)
            {
                return i;
            }
        }

        return All.Count;
    }

    /// <summary>Appended to the name of a custom role that used the name of a built-in role before it existed (migration, restore).</summary>
    public const string RenamedSuffix = " (custom)";
}

/// <summary>
/// Names of the built-in roles, for Identity calls that take a role name (see <see cref="BuiltInRoles"/>).
/// <see cref="SignedInUsers"/> has no stored members: <c>IsInRoleAsync</c> is always false for it; use <see cref="UserRoleQueries"/>.
/// </summary>
public static class Roles
{
    public const string Administrator = "Administrator";
    public const string SignedInUsers = "Signed-in users";
}
