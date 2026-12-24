using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddSignedInUsersRole : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A custom role may already use the name; rename it so the unique name index allows the built-in role.
        migrationBuilder.Sql("""
            UPDATE "AspNetRoles" SET "Name" = 'Signed-in users (custom)', "NormalizedName" = 'SIGNED-IN USERS (CUSTOM)'
            WHERE "NormalizedName" = 'SIGNED-IN USERS';
            """);

        migrationBuilder.InsertData(
            table: "AspNetRoles",
            columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
            values: new object[] { "5f0c9e1d-7a2b-4c3e-8d6f-1b9a0e2c4d7f", "5f0c9e1d-7a2b-4c3e-8d6f-1b9a0e2c4d7f", "Signed-in users", "SIGNED-IN USERS" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DELETE FROM "AspNetRoleClaims" WHERE "RoleId" = '5f0c9e1d-7a2b-4c3e-8d6f-1b9a0e2c4d7f';""");
        migrationBuilder.DeleteData(
            table: "AspNetRoles",
            keyColumn: "Id",
            keyValue: "5f0c9e1d-7a2b-4c3e-8d6f-1b9a0e2c4d7f");
    }
}
