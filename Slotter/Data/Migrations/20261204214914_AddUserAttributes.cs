using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations
{
    /// <inheritdoc />
    public partial class AddUserAttributes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Phone numbers are no longer used; the Identity column stays.
            migrationBuilder.Sql("UPDATE AspNetUsers SET PhoneNumber = NULL;");

            // Native DROP COLUMN (SQLite 3.35+) instead of DropColumn: EF would rebuild the table, which runs
            // partly outside the migration transaction (PRAGMA foreign_keys).
            migrationBuilder.Sql("""
                ALTER TABLE "AspNetUsers" DROP COLUMN "Office";
                ALTER TABLE "AspNetUsers" DROP COLUMN "Title";
                """);

            migrationBuilder.CreateTable(
                name: "UserAttributeValues",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Value = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAttributeValues", x => new { x.UserId, x.Key });
                    table.ForeignKey(
                        name: "FK_UserAttributeValues_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserAttributeValues");

            migrationBuilder.AddColumn<string>(
                name: "Office",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);
        }
    }
}
