using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261227222938_AddEventMinimumParticipants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MinimumLeadAmount",
            table: "EventTemplates",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "MinimumLeadUnit",
            table: "EventTemplates",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MinimumParticipants",
            table: "EventTemplates",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "CancelledAutomatically",
            table: "Events",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "MinimumCheckedAt",
            table: "Events",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MinimumLeadAmount",
            table: "Events",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "MinimumLeadUnit",
            table: "Events",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MinimumParticipants",
            table: "Events",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MinimumLeadAmount",
            table: "EventTemplates");

        migrationBuilder.DropColumn(
            name: "MinimumLeadUnit",
            table: "EventTemplates");

        migrationBuilder.DropColumn(
            name: "MinimumParticipants",
            table: "EventTemplates");

        migrationBuilder.DropColumn(
            name: "CancelledAutomatically",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "MinimumCheckedAt",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "MinimumLeadAmount",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "MinimumLeadUnit",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "MinimumParticipants",
            table: "Events");
    }
}
