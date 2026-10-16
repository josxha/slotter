namespace Slotter.Data;

/// <summary>
/// An application capability such as <c>Users.Manage</c>. Rows are synchronized from
/// <see cref="Slotter.Authorization.Permissions"/> on startup; display texts come from the resources.
/// </summary>
public class Permission
{
    public int Id { get; set; }

    public required string Name { get; set; }
}
