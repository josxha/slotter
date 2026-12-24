using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddCalendarFeedToken : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CalendarFeedToken",
            table: "AspNetUsers",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_CalendarFeedToken",
            table: "AspNetUsers",
            column: "CalendarFeedToken",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AspNetUsers_CalendarFeedToken",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "CalendarFeedToken",
            table: "AspNetUsers");
    }
}
