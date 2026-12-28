using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class WaitingListNotices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AnnouncedFreePlaces",
            table: "Events",
            type: "integer",
            nullable: true);

        // The waiting list no longer promotes; stored templates of the removed email type have no use.
        migrationBuilder.Sql("""DELETE FROM "EmailTemplates" WHERE "Type" = 'WaitingListPromoted';""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AnnouncedFreePlaces",
            table: "Events");
    }
}
