using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddEventTemplates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EventTemplates",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                Places = table.Column<int>(type: "integer", nullable: true),
                Fee = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: true),
                ResponsibleUserId = table.Column<string>(type: "text", nullable: true),
                ChangedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                RegistrationEnabled = table.Column<bool>(type: "boolean", nullable: false),
                RegistrationAccess = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventTemplates", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventTemplates_AspNetUsers_ResponsibleUserId",
                    column: x => x.ResponsibleUserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "EventTemplateCompletionRoles",
            columns: table => new
            {
                TemplateId = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventTemplateCompletionRoles", x => new { x.TemplateId, x.RoleId });
                table.ForeignKey(
                    name: "FK_EventTemplateCompletionRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventTemplateCompletionRoles_EventTemplates_TemplateId",
                    column: x => x.TemplateId,
                    principalTable: "EventTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventTemplateQuestions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TemplateId = table.Column<int>(type: "integer", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Required = table.Column<bool>(type: "boolean", nullable: false),
                MaxLength = table.Column<int>(type: "integer", nullable: false),
                Choices = table.Column<string>(type: "text", nullable: false),
                Url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventTemplateQuestions", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventTemplateQuestions_EventTemplates_TemplateId",
                    column: x => x.TemplateId,
                    principalTable: "EventTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventTemplateRegistrationRoles",
            columns: table => new
            {
                TemplateId = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventTemplateRegistrationRoles", x => new { x.TemplateId, x.RoleId });
                table.ForeignKey(
                    name: "FK_EventTemplateRegistrationRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventTemplateRegistrationRoles_EventTemplates_TemplateId",
                    column: x => x.TemplateId,
                    principalTable: "EventTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventTemplateResources",
            columns: table => new
            {
                TemplateId = table.Column<int>(type: "integer", nullable: false),
                ResourceId = table.Column<int>(type: "integer", nullable: false),
                Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Instances = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventTemplateResources", x => new { x.TemplateId, x.ResourceId, x.Mode });
                table.ForeignKey(
                    name: "FK_EventTemplateResources_EventTemplates_TemplateId",
                    column: x => x.TemplateId,
                    principalTable: "EventTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventTemplateResources_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplateCompletionRoles_RoleId",
            table: "EventTemplateCompletionRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplateQuestions_TemplateId_Position",
            table: "EventTemplateQuestions",
            columns: new[] { "TemplateId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplateRegistrationRoles_RoleId",
            table: "EventTemplateRegistrationRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplateResources_ResourceId",
            table: "EventTemplateResources",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplates_ResponsibleUserId",
            table: "EventTemplates",
            column: "ResponsibleUserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EventTemplateCompletionRoles");

        migrationBuilder.DropTable(
            name: "EventTemplateQuestions");

        migrationBuilder.DropTable(
            name: "EventTemplateRegistrationRoles");

        migrationBuilder.DropTable(
            name: "EventTemplateResources");

        migrationBuilder.DropTable(
            name: "EventTemplates");
    }
}
