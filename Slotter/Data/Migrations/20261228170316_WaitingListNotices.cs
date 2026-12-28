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

        // Waiting-list entries no longer keep answers, a fee or a budget reservation. Entries that paid from the wallet keep their fee
        // until the waiting-list job refunds the payment (EventRegistrationService.ProcessAsync).
        migrationBuilder.Sql("""
            UPDATE "EventRegistrations" r
            SET "Answers" = '[]', "BudgetId" = NULL, "BudgetPurpose" = NULL,
                "Fee" = CASE WHEN EXISTS (SELECT 1 FROM "WalletTransactions" t WHERE t."EventRegistrationId" = r."Id") THEN r."Fee" END
            WHERE r."Status" = 'Waiting';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AnnouncedFreePlaces",
            table: "Events");
    }
}
