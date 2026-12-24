using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class EventCompletionRoles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EventCompletionRoles",
            columns: table => new
            {
                EventId = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventCompletionRoles", x => new { x.EventId, x.RoleId });
                table.ForeignKey(
                    name: "FK_EventCompletionRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventCompletionRoles_Events_EventId",
                    column: x => x.EventId,
                    principalTable: "Events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EventCompletionRoles_RoleId",
            table: "EventCompletionRoles",
            column: "RoleId");

        migrationBuilder.Sql("""
            INSERT INTO "EventCompletionRoles" ("EventId", "RoleId")
            SELECT "Id", "CompletionRoleId" FROM "Events" WHERE "CompletionRoleId" IS NOT NULL;
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_Events_AspNetRoles_CompletionRoleId",
            table: "Events");

        migrationBuilder.DropIndex(
            name: "IX_Events_CompletionRoleId",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "CompletionRoleId",
            table: "Events");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CompletionRoleId",
            table: "Events",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Events_CompletionRoleId",
            table: "Events",
            column: "CompletionRoleId");

        migrationBuilder.AddForeignKey(
            name: "FK_Events_AspNetRoles_CompletionRoleId",
            table: "Events",
            column: "CompletionRoleId",
            principalTable: "AspNetRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.Sql("""
            UPDATE "Events" e SET "CompletionRoleId" = (SELECT min(c."RoleId") FROM "EventCompletionRoles" c WHERE c."EventId" = e."Id");
            """);

        migrationBuilder.DropTable(
            name: "EventCompletionRoles");
    }
}
