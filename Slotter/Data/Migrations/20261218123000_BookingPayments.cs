using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Migrations;

/// <inheritdoc />
public partial class BookingPayments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Payments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                BookingId = table.Column<int>(type: "integer", nullable: true),
                EventRegistrationId = table.Column<int>(type: "integer", nullable: true),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ById = table.Column<string>(type: "text", nullable: true),
                Provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payments", x => x.Id);
                table.CheckConstraint("CK_Payments_Subject", "(\"BookingId\" IS NULL) <> (\"EventRegistrationId\" IS NULL)");
                table.ForeignKey(
                    name: "FK_Payments_AspNetUsers_ById",
                    column: x => x.ById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Payments_Bookings_BookingId",
                    column: x => x.BookingId,
                    principalTable: "Bookings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Payments_EventRegistrations_EventRegistrationId",
                    column: x => x.EventRegistrationId,
                    principalTable: "EventRegistrations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Payments_BookingId_Id",
            table: "Payments",
            columns: new[] { "BookingId", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_Payments_ById",
            table: "Payments",
            column: "ById");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_EventRegistrationId_Id",
            table: "Payments",
            columns: new[] { "EventRegistrationId", "Id" });

        // Payment marks of event registrations move to the shared payment table.
        migrationBuilder.Sql("""
            INSERT INTO "Payments" ("EventRegistrationId", "Status", "At", "ById")
            SELECT "Id", 'Paid', "PaidAt", "PaidById" FROM "EventRegistrations" WHERE "PaidAt" IS NOT NULL
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_EventRegistrations_AspNetUsers_PaidById",
            table: "EventRegistrations");

        migrationBuilder.DropIndex(
            name: "IX_EventRegistrations_PaidById",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "PaidAt",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "PaidById",
            table: "EventRegistrations");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "PaidAt",
            table: "EventRegistrations",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PaidById",
            table: "EventRegistrations",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventRegistrations_PaidById",
            table: "EventRegistrations",
            column: "PaidById");

        migrationBuilder.AddForeignKey(
            name: "FK_EventRegistrations_AspNetUsers_PaidById",
            table: "EventRegistrations",
            column: "PaidById",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        // Only registrations whose latest mark is "paid" keep a payment mark; booking payments are dropped.
        migrationBuilder.Sql("""
            UPDATE "EventRegistrations" r SET "PaidAt" = p."At", "PaidById" = p."ById"
            FROM (SELECT DISTINCT ON ("EventRegistrationId") "EventRegistrationId", "Status", "At", "ById"
                  FROM "Payments" WHERE "EventRegistrationId" IS NOT NULL ORDER BY "EventRegistrationId", "Id" DESC) p
            WHERE p."EventRegistrationId" = r."Id" AND p."Status" = 'Paid'
            """);

        migrationBuilder.DropTable(
            name: "Payments");
    }
}
