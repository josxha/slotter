using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class RemoveEventTemplateResponsible : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_EventTemplates_AspNetUsers_ResponsibleUserId",
            table: "EventTemplates");

        migrationBuilder.DropIndex(
            name: "IX_EventTemplates_ResponsibleUserId",
            table: "EventTemplates");

        migrationBuilder.DropColumn(
            name: "ResponsibleUserId",
            table: "EventTemplates");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ResponsibleUserId",
            table: "EventTemplates",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplates_ResponsibleUserId",
            table: "EventTemplates",
            column: "ResponsibleUserId");

        migrationBuilder.AddForeignKey(
            name: "FK_EventTemplates_AspNetUsers_ResponsibleUserId",
            table: "EventTemplates",
            column: "ResponsibleUserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }
}
