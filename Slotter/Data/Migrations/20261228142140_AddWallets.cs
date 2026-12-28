using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261228142140_AddWallets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Details",
            table: "Payments",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "ManualAmount",
            table: "Payments",
            type: "numeric(11,2)",
            precision: 11,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "WalletAmount",
            table: "Payments",
            type: "numeric(11,2)",
            precision: 11,
            scale: 2,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WalletTransactions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(11,2)", precision: 11, scale: 2, nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ById = table.Column<string>(type: "text", nullable: true),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                BookingId = table.Column<int>(type: "integer", nullable: true),
                EventRegistrationId = table.Column<int>(type: "integer", nullable: true),
                OfManualPayment = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WalletTransactions", x => x.Id);
                table.CheckConstraint("CK_WalletTransactions_Amount", "\"Amount\" > 0");
                table.ForeignKey(
                    name: "FK_WalletTransactions_AspNetUsers_ById",
                    column: x => x.ById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WalletTransactions_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_WalletTransactions_Bookings_BookingId",
                    column: x => x.BookingId,
                    principalTable: "Bookings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WalletTransactions_EventRegistrations_EventRegistrationId",
                    column: x => x.EventRegistrationId,
                    principalTable: "EventRegistrations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.UpdateData(
            table: "BackupSchedules",
            keyColumn: "Id",
            keyValue: 1,
            column: "Sections",
            value: "Roles,Users,Resources,Budgets,BlockedTimes,Events,Bookings,Wallets,Announcements,EmailTemplates,Wiki");

        migrationBuilder.CreateIndex(
            name: "IX_WalletTransactions_BookingId",
            table: "WalletTransactions",
            column: "BookingId");

        migrationBuilder.CreateIndex(
            name: "IX_WalletTransactions_ById",
            table: "WalletTransactions",
            column: "ById");

        migrationBuilder.CreateIndex(
            name: "IX_WalletTransactions_EventRegistrationId",
            table: "WalletTransactions",
            column: "EventRegistrationId");

        migrationBuilder.CreateIndex(
            name: "IX_WalletTransactions_UserId_Id",
            table: "WalletTransactions",
            columns: new[] { "UserId", "Id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WalletTransactions");

        migrationBuilder.DropColumn(
            name: "Details",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "ManualAmount",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "WalletAmount",
            table: "Payments");

        migrationBuilder.UpdateData(
            table: "BackupSchedules",
            keyColumn: "Id",
            keyValue: 1,
            column: "Sections",
            value: "Roles,Users,Resources,Budgets,BlockedTimes,Events,Bookings,Announcements,EmailTemplates,Wiki");
    }
}
