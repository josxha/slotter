namespace Slotter.Authorization;

public static class RoleIssueCodes
{
    public const string NameRequired = "NameRequired";
    public const string NameTooLong = "NameTooLong";
    public const string NameInUse = "NameInUse";
    public const string RoleNotFound = "RoleNotFound";
    public const string BuiltInRole = "BuiltInRole";
    public const string LastAdministrator = "LastAdministrator";
    public const string UserNotFound = "UserNotFound";
    public const string AlreadyMember = "AlreadyMember";
    public const string NotPermitted = "NotPermitted";
    public const string AdministratorsOnly = "AdministratorsOnly";
    public const string RoleUsedByResource = "RoleUsedByResource";
    public const string MissingPermissions = "MissingPermissions";

    /// <summary>The role is used by a resource or option value and the acting user is not a member of it.</summary>
    public const string RoleNotHeld = "RoleNotHeld";
}

/// <summary>Role rules without database access.</summary>
public static class RoleRules
{
    public const int NameMaxLength = 64;

    public static string NormalizeName(string? name) => (name ?? "").Trim();

    /// <summary>Issue code for an invalid name, or null. Expects a trimmed name.</summary>
    public static string? ValidateName(string name) => name.Length switch
    {
        0 => RoleIssueCodes.NameRequired,
        > NameMaxLength => RoleIssueCodes.NameTooLong,
        _ => null,
    };

    public static bool IsBuiltIn(string? normalizedName) => normalizedName == Roles.NormalizedAdministrator;

    /// <summary>
    /// True if the acting user holds every permission of the role, so changing the role or its members cannot grant
    /// permissions the actor does not have.
    /// </summary>
    public static bool CanPassOn(IReadOnlySet<string> actorPermissions, IEnumerable<string> rolePermissions) =>
        rolePermissions.All(actorPermissions.Contains);

    /// <summary>The permissions of <paramref name="rolePermissions"/> the actor holds and so may pass on (e.g. when copying a role).</summary>
    public static IEnumerable<string> PassableSubset(IReadOnlySet<string> actorPermissions, IEnumerable<string> rolePermissions) =>
        rolePermissions.Where(actorPermissions.Contains);

    /// <summary>Known permissions from <paramref name="permissions"/>, distinct, in catalog order.</summary>
    public static IReadOnlyList<string> FilterPermissions(IEnumerable<string?> permissions)
    {
        var set = permissions.Where(p => p is not null).ToHashSet();
        return Permissions.All.Where(set.Contains).ToList();
    }
}
