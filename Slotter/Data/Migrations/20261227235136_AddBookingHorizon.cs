using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddBookingHorizon : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BookingHorizonMinutes",
            table: "Resources",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BookingHorizonMinutes",
            table: "ResourceGroups",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BookingHorizonMinutes",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "BookingHorizonMinutes",
            table: "ResourceGroups");
    }
}
