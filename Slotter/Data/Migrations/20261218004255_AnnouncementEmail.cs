using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations;

/// <inheritdoc />
public partial class AnnouncementEmail : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "EmailRecipients",
            table: "Announcements",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "EmailSentAt",
            table: "Announcements",
            type: "timestamp without time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EmailRecipients",
            table: "Announcements");

        migrationBuilder.DropColumn(
            name: "EmailSentAt",
            table: "Announcements");
    }
}
