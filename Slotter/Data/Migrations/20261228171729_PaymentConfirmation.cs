using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class PaymentConfirmation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAt",
            table: "EventRegistrations",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PaymentDueAt",
            table: "EventRegistrations",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAt",
            table: "Bookings",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PaymentDueAt",
            table: "Bookings",
            type: "timestamp without time zone",
            nullable: true);

        // Existing bookings and registrations stay valid: confirmed when they were saved.
        migrationBuilder.Sql("""UPDATE "Bookings" SET "ConfirmedAt" = "CreatedAt";""");
        migrationBuilder.Sql("""UPDATE "EventRegistrations" SET "ConfirmedAt" = "RegisteredAt" WHERE "Status" IN ('Registered', 'Cancelled');""");

        migrationBuilder.CreateIndex(
            name: "IX_EventRegistrations_PaymentDueAt",
            table: "EventRegistrations",
            column: "PaymentDueAt",
            filter: "\"ConfirmedAt\" IS NULL AND \"CancelledAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_PaymentDueAt",
            table: "Bookings",
            column: "PaymentDueAt",
            filter: "\"ConfirmedAt\" IS NULL AND \"CancelledAt\" IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_EventRegistrations_PaymentDueAt",
            table: "EventRegistrations");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_PaymentDueAt",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "ConfirmedAt",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "PaymentDueAt",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "ConfirmedAt",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "PaymentDueAt",
            table: "Bookings");
    }
}
