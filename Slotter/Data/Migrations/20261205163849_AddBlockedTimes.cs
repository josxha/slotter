using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBlockedTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BlockedTimes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Start = table.Column<DateTime>(type: "TEXT", nullable: false),
                    End = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Instances = table.Column<int>(type: "INTEGER", nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    CreatedById = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockedTimes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BlockedTimes_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "BlockedTimeResources",
                columns: table => new
                {
                    BlockedTimeId = table.Column<int>(type: "INTEGER", nullable: false),
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockedTimeResources", x => new { x.BlockedTimeId, x.ResourceId });
                    table.ForeignKey(
                        name: "FK_BlockedTimeResources_BlockedTimes_BlockedTimeId",
                        column: x => x.BlockedTimeId,
                        principalTable: "BlockedTimes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BlockedTimeResources_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BlockedTimeResources_ResourceId",
                table: "BlockedTimeResources",
                column: "ResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_BlockedTimes_CreatedById",
                table: "BlockedTimes",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_BlockedTimes_Start_End",
                table: "BlockedTimes",
                columns: new[] { "Start", "End" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BlockedTimeResources");

            migrationBuilder.DropTable(
                name: "BlockedTimes");
        }
    }
}
