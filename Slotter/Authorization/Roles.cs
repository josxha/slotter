namespace Slotter.Authorization;

public static class Roles
{
    /// <summary>Built-in role holding every permission. Seeded with the schema (<c>ApplicationDbContext.AdministratorRoleId</c>).</summary>
    public const string Administrator = "Administrator";

    public const string NormalizedAdministrator = "ADMINISTRATOR";
}
