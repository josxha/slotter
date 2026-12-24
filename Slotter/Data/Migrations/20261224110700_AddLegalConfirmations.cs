using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddLegalConfirmations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "PrivacyPolicyConfirmedAt",
            table: "AspNetUsers",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "TermsAcceptedAt",
            table: "AspNetUsers",
            type: "timestamp without time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PrivacyPolicyConfirmedAt",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "TermsAcceptedAt",
            table: "AspNetUsers");
    }
}
