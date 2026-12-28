using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class ResourceSets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Kind",
            table: "Resources",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "SetId",
            table: "Resources",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Resources_SetId",
            table: "Resources",
            column: "SetId");

        migrationBuilder.AddForeignKey(
            name: "FK_Resources_Resources_SetId",
            table: "Resources",
            column: "SetId",
            principalTable: "Resources",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        // No data migration: instance counts are dropped; operators recreate sets with members (decision log).
        migrationBuilder.Sql("UPDATE \"Resources\" SET \"Instances\" = 1;");

        // Blocked instances move from the block to each of its resources.
        migrationBuilder.AddColumn<int>(
            name: "Instances",
            table: "BlockedTimeResources",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE "BlockedTimeResources" AS r SET "Instances" = b."Instances"
            FROM "BlockedTimes" AS b WHERE b."Id" = r."BlockedTimeId";
            """);

        migrationBuilder.DropColumn(
            name: "Instances",
            table: "BlockedTimes");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Resources_Resources_SetId",
            table: "Resources");

        migrationBuilder.DropIndex(
            name: "IX_Resources_SetId",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "Kind",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "SetId",
            table: "Resources");

        migrationBuilder.AddColumn<int>(
            name: "Instances",
            table: "BlockedTimes",
            type: "integer",
            nullable: true);

        migrationBuilder.DropColumn(
            name: "Instances",
            table: "BlockedTimeResources");
    }
}
