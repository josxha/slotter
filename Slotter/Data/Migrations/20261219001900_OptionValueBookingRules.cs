using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261219001900_OptionValueBookingRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "EndRule",
            table: "ResourceOptionValues",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MinDurationMinutes",
            table: "ResourceOptionValues",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "SlotMinutes",
            table: "ResourceOptionValues",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EndRule",
            table: "ResourceOptionValues");

        migrationBuilder.DropColumn(
            name: "MinDurationMinutes",
            table: "ResourceOptionValues");

        migrationBuilder.DropColumn(
            name: "SlotMinutes",
            table: "ResourceOptionValues");
    }
}
