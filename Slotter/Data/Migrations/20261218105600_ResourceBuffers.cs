using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations;

/// <inheritdoc />
public partial class ResourceBuffers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BufferAfterMinutes",
            table: "Resources",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "BufferBeforeMinutes",
            table: "Resources",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BufferAfterMinutes",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "BufferBeforeMinutes",
            table: "Resources");
    }
}
