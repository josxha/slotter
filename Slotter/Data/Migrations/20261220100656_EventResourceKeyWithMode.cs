using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class EventResourceKeyWithMode : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropPrimaryKey(
            name: "PK_EventResources",
            table: "EventResources");

        migrationBuilder.AddPrimaryKey(
            name: "PK_EventResources",
            table: "EventResources",
            columns: new[] { "EventId", "ResourceId", "Mode" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropPrimaryKey(
            name: "PK_EventResources",
            table: "EventResources");

        migrationBuilder.AddPrimaryKey(
            name: "PK_EventResources",
            table: "EventResources",
            columns: new[] { "EventId", "ResourceId" });
    }
}
