using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <summary>Bookings of events belong to the event, not to its responsible user.</summary>
public partial class EventBookingsWithoutUser : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // EF Core has no operation for a conditional data update.
        migrationBuilder.Sql("""
            UPDATE "Bookings" SET "UserId" = NULL WHERE "EventId" IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Not reversible: the event's responsible user is not the former user of bookings anonymized by data cleanup or of cancelled
        // bookings of an earlier responsible user.
    }
}
