using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class BookingFieldValueUnbounded : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Value",
            table: "BookingFieldValues",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(8000)",
            oldMaxLength: 8000);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Value",
            table: "BookingFieldValues",
            type: "character varying(8000)",
            maxLength: 8000,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text");
    }
}
