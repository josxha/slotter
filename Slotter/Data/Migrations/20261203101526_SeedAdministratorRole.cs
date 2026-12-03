using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations
{
    /// <summary>Creates the built-in role "Administrator" unless it exists (earlier versions created it at startup).</summary>
    public partial class SeedAdministratorRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
                SELECT 'b6a1f3c2-0d4e-4f5a-9c8b-7e2d1a3f4b5c', 'Administrator', 'ADMINISTRATOR', 'b6a1f3c2-0d4e-4f5a-9c8b-7e2d1a3f4b5c'
                WHERE NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = 'ADMINISTRATOR');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep the role: earlier versions use it too.
        }
    }
}
