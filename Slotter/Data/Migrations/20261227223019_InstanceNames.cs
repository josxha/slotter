using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261227223019_InstanceNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ResourceInstances",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ResourceId = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceInstances", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResourceInstances_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BlockedTimeInstances",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                BlockedTimeId = table.Column<int>(type: "integer", nullable: false),
                ResourceId = table.Column<int>(type: "integer", nullable: false),
                InstanceId = table.Column<int>(type: "integer", nullable: true),
                InstanceName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BlockedTimeInstances", x => x.Id);
                table.ForeignKey(
                    name: "FK_BlockedTimeInstances_BlockedTimes_BlockedTimeId",
                    column: x => x.BlockedTimeId,
                    principalTable: "BlockedTimes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BlockedTimeInstances_ResourceInstances_InstanceId",
                    column: x => x.InstanceId,
                    principalTable: "ResourceInstances",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_BlockedTimeInstances_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BlockedTimeInstances_BlockedTimeId",
            table: "BlockedTimeInstances",
            column: "BlockedTimeId");

        migrationBuilder.CreateIndex(
            name: "IX_BlockedTimeInstances_InstanceId",
            table: "BlockedTimeInstances",
            column: "InstanceId");

        migrationBuilder.CreateIndex(
            name: "IX_BlockedTimeInstances_ResourceId",
            table: "BlockedTimeInstances",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceInstances_ResourceId_NormalizedName",
            table: "ResourceInstances",
            columns: new[] { "ResourceId", "NormalizedName" },
            unique: true);

        // Existing resources with n > 1 instances get the names "1" to "n" at positions 0 to n - 1.
        migrationBuilder.Sql("""
            INSERT INTO "ResourceInstances" ("ResourceId", "Name", "NormalizedName", "Position")
            SELECT r."Id", n::text, n::text, n - 1
            FROM "Resources" r CROSS JOIN LATERAL generate_series(1, r."Instances") AS n
            WHERE r."Instances" > 1;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BlockedTimeInstances");

        migrationBuilder.DropTable(
            name: "ResourceInstances");
    }
}
