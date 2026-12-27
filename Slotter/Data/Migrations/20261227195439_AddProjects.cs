using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddProjects : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ProjectId",
            table: "Payments",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ProjectId",
            table: "Events",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ProjectId",
            table: "EventRegistrations",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProjectPurpose",
            table: "EventRegistrations",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ProjectId",
            table: "Bookings",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProjectPurpose",
            table: "Bookings",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Projects",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                OwnerId = table.Column<string>(type: "text", nullable: true),
                CreatedById = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Budget = table.Column<decimal>(type: "numeric(11,2)", precision: 11, scale: 2, nullable: false),
                FirstDay = table.Column<DateOnly>(type: "date", nullable: false),
                LastDay = table.Column<DateOnly>(type: "date", nullable: false),
                MayOverdraw = table.Column<bool>(type: "boolean", nullable: false),
                PurposeMode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Projects", x => x.Id);
                table.ForeignKey(
                    name: "FK_Projects_AspNetUsers_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Projects_AspNetUsers_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "ProjectChanges",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ProjectId = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ActorId = table.Column<string>(type: "text", nullable: true),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Fields = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectChanges_AspNetUsers_ActorId",
                    column: x => x.ActorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_ProjectChanges_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProjectMembers",
            columns: table => new
            {
                ProjectId = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectMembers", x => new { x.ProjectId, x.UserId });
                table.ForeignKey(
                    name: "FK_ProjectMembers_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProjectMembers_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Bookings and events depend on projects: schedules with one of them get the new section after resources.
        migrationBuilder.Sql(
            "UPDATE \"BackupSchedules\" SET \"Sections\" = regexp_replace(\"Sections\", '(^|,)Resources(,|$)', '\\1Resources,Projects\\2') " +
            "WHERE \"Sections\" ~ '(^|,)(Bookings|Events)(,|$)' AND \"Sections\" !~ '(^|,)Projects(,|$)';");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_ProjectId",
            table: "Payments",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_Events_ProjectId",
            table: "Events",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_EventRegistrations_ProjectId",
            table: "EventRegistrations",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_ProjectId",
            table: "Bookings",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectChanges_ActorId",
            table: "ProjectChanges",
            column: "ActorId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectChanges_ProjectId",
            table: "ProjectChanges",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMembers_UserId",
            table: "ProjectMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_CreatedById",
            table: "Projects",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_OwnerId",
            table: "Projects",
            column: "OwnerId");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Projects_ProjectId",
            table: "Bookings",
            column: "ProjectId",
            principalTable: "Projects",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventRegistrations_Projects_ProjectId",
            table: "EventRegistrations",
            column: "ProjectId",
            principalTable: "Projects",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Events_Projects_ProjectId",
            table: "Events",
            column: "ProjectId",
            principalTable: "Projects",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Payments_Projects_ProjectId",
            table: "Payments",
            column: "ProjectId",
            principalTable: "Projects",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Projects_ProjectId",
            table: "Bookings");

        migrationBuilder.DropForeignKey(
            name: "FK_EventRegistrations_Projects_ProjectId",
            table: "EventRegistrations");

        migrationBuilder.DropForeignKey(
            name: "FK_Events_Projects_ProjectId",
            table: "Events");

        migrationBuilder.DropForeignKey(
            name: "FK_Payments_Projects_ProjectId",
            table: "Payments");

        migrationBuilder.DropTable(
            name: "ProjectChanges");

        migrationBuilder.DropTable(
            name: "ProjectMembers");

        migrationBuilder.DropTable(
            name: "Projects");

        migrationBuilder.DropIndex(
            name: "IX_Payments_ProjectId",
            table: "Payments");

        migrationBuilder.DropIndex(
            name: "IX_Events_ProjectId",
            table: "Events");

        migrationBuilder.DropIndex(
            name: "IX_EventRegistrations_ProjectId",
            table: "EventRegistrations");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_ProjectId",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "ProjectId",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "ProjectId",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "ProjectId",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "ProjectPurpose",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "ProjectId",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "ProjectPurpose",
            table: "Bookings");

        migrationBuilder.Sql(
            "UPDATE \"BackupSchedules\" SET \"Sections\" = trim(both ',' from regexp_replace(\"Sections\", '(^|,)Projects(?=,|$)', '', 'g'));");
    }
}
