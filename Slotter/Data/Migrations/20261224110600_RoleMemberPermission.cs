using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <summary>"Manage role members" is split from "Manage roles"; roles with "Manage roles" keep member changes.</summary>
public partial class RoleMemberPermission : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO "AspNetRoleClaims" ("RoleId", "ClaimType", "ClaimValue")
            SELECT c."RoleId", c."ClaimType", 'ManageRoleMembers' FROM "AspNetRoleClaims" c
            WHERE c."ClaimType" = 'slotter:permission' AND c."ClaimValue" = 'ManageRoles'
              AND NOT EXISTS (SELECT 1 FROM "AspNetRoleClaims" m
                              WHERE m."RoleId" = c."RoleId" AND m."ClaimType" = 'slotter:permission' AND m."ClaimValue" = 'ManageRoleMembers');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DELETE FROM "AspNetRoleClaims" WHERE "ClaimType" = 'slotter:permission' AND "ClaimValue" = 'ManageRoleMembers';""");
    }
}
