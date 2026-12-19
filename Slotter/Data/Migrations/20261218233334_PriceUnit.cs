using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class PriceUnit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Existing prices keep their amounts and become prices per hour, so every stored total stays the same.
        migrationBuilder.RenameColumn(
            name: "PricePerHour",
            table: "Resources",
            newName: "Price");

        migrationBuilder.RenameColumn(
            name: "PricePerHour",
            table: "ResourceOptionValues",
            newName: "Price");

        migrationBuilder.RenameColumn(
            name: "PricePerHour",
            table: "BookingValues",
            newName: "Price");

        migrationBuilder.AddColumn<string>(
            name: "PriceUnit",
            table: "Resources",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Hour");

        migrationBuilder.AddColumn<string>(
            name: "PriceUnit",
            table: "ResourceOptionValues",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Hour");

        migrationBuilder.AddColumn<string>(
            name: "PriceUnit",
            table: "BookingValues",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Hour");

        migrationBuilder.AddColumn<decimal>(
            name: "PricePerDay",
            table: "Bookings",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);
    }

    /// <inheritdoc />
    /// <remarks>Day prices would count as hourly prices after a downgrade.</remarks>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Downgrading below PriceUnit is not supported; restore a backup instead.");
}
