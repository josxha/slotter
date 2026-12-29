using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddLending : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "LateFee",
            table: "Resources",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "LateFeeKind",
            table: "Resources",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "None");

        migrationBuilder.AddColumn<string>(
            name: "LateFeeUnit",
            table: "Resources",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Day");

        migrationBuilder.AddColumn<bool>(
            name: "Lendable",
            table: "Resources",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "LateFee",
            table: "ResourceGroups",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "LateFeeKind",
            table: "ResourceGroups",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "None");

        migrationBuilder.AddColumn<string>(
            name: "LateFeeUnit",
            table: "ResourceGroups",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Day");

        migrationBuilder.AddColumn<bool>(
            name: "Lendable",
            table: "ResourceGroups",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AlterColumn<int>(
            name: "ResourceId",
            table: "Bookings",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AddColumn<string>(
            name: "Devices",
            table: "Bookings",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'[]'::jsonb");

        migrationBuilder.AddColumn<DateTime>(
            name: "HandedOverAt",
            table: "Bookings",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandedOverById",
            table: "Bookings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsLoan",
            table: "Bookings",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "LateFee",
            table: "Bookings",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "ManualPrice",
            table: "Bookings",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "OverdueNoticeSentAt",
            table: "Bookings",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "PricePerWeek",
            table: "Bookings",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<DateTime>(
            name: "ReturnedAt",
            table: "Bookings",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_HandedOverById",
            table: "Bookings",
            column: "HandedOverById");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_AspNetUsers_HandedOverById",
            table: "Bookings",
            column: "HandedOverById",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_AspNetUsers_HandedOverById",
            table: "Bookings");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_HandedOverById",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "LateFee",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "LateFeeKind",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "LateFeeUnit",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "Lendable",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "LateFee",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "LateFeeKind",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "LateFeeUnit",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "Lendable",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "Devices",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "HandedOverAt",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "HandedOverById",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "IsLoan",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "LateFee",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "ManualPrice",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "OverdueNoticeSentAt",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "PricePerWeek",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "ReturnedAt",
            table: "Bookings");

        // Loans without a resource cannot exist without the column being nullable.
        migrationBuilder.Sql("DELETE FROM \"Bookings\" WHERE \"ResourceId\" IS NULL;");

        migrationBuilder.AlterColumn<int>(
            name: "ResourceId",
            table: "Bookings",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);
    }
}
