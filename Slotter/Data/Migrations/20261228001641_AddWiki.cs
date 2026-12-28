using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261228001641_AddWiki : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WikiPages",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                NormalizedTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Address = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                PlainText = table.Column<string>(type: "text", nullable: false),
                ParentId = table.Column<int>(type: "integer", nullable: true),
                Audience = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WikiPages", x => x.Id);
                table.ForeignKey(
                    name: "FK_WikiPages_WikiPages_ParentId",
                    column: x => x.ParentId,
                    principalTable: "WikiPages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WikiPageResources",
            columns: table => new
            {
                PageId = table.Column<int>(type: "integer", nullable: false),
                ResourceId = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WikiPageResources", x => new { x.PageId, x.ResourceId });
                table.ForeignKey(
                    name: "FK_WikiPageResources_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_WikiPageResources_WikiPages_PageId",
                    column: x => x.PageId,
                    principalTable: "WikiPages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WikiPageRoles",
            columns: table => new
            {
                PageId = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WikiPageRoles", x => new { x.PageId, x.RoleId });
                table.ForeignKey(
                    name: "FK_WikiPageRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_WikiPageRoles_WikiPages_PageId",
                    column: x => x.PageId,
                    principalTable: "WikiPages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WikiPageVersions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PageId = table.Column<int>(type: "integer", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                AuthorId = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WikiPageVersions", x => x.Id);
                table.ForeignKey(
                    name: "FK_WikiPageVersions_AspNetUsers_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WikiPageVersions_WikiPages_PageId",
                    column: x => x.PageId,
                    principalTable: "WikiPages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.UpdateData(
            table: "BackupSchedules",
            keyColumn: "Id",
            keyValue: 1,
            column: "Sections",
            value: "Roles,Users,Resources,Budgets,BlockedTimes,Events,Bookings,Announcements,EmailTemplates,Wiki");

        migrationBuilder.CreateIndex(
            name: "IX_WikiPageResources_ResourceId",
            table: "WikiPageResources",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_WikiPageRoles_RoleId",
            table: "WikiPageRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_WikiPages_Address",
            table: "WikiPages",
            column: "Address",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WikiPages_NormalizedTitle",
            table: "WikiPages",
            column: "NormalizedTitle",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WikiPages_ParentId",
            table: "WikiPages",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_WikiPageVersions_AuthorId",
            table: "WikiPageVersions",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_WikiPageVersions_PageId_Number",
            table: "WikiPageVersions",
            columns: new[] { "PageId", "Number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WikiPageResources");

        migrationBuilder.DropTable(
            name: "WikiPageRoles");

        migrationBuilder.DropTable(
            name: "WikiPageVersions");

        migrationBuilder.DropTable(
            name: "WikiPages");

        migrationBuilder.UpdateData(
            table: "BackupSchedules",
            keyColumn: "Id",
            keyValue: 1,
            column: "Sections",
            value: "Roles,Users,Resources,Budgets,BlockedTimes,Events,Bookings,Announcements,EmailTemplates");
    }
}
