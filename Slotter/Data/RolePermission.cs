namespace Slotter.Data;

/// <summary>Grants one <see cref="Permission"/> to one Identity role.</summary>
public class RolePermission
{
    public required string RoleId { get; set; }

    public int PermissionId { get; set; }
}
