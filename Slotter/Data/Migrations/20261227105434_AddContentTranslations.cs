using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddContentTranslations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "Resources",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "ResourceOptionValues",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "ResourceOptions",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "ResourceGroups",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "EventTemplates",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "Events",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "OptionNameTranslations",
            table: "BookingValues",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "ValueNameTranslations",
            table: "BookingValues",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "ResourceNameTranslations",
            table: "Bookings",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");

        migrationBuilder.AddColumn<string>(
            name: "Translations",
            table: "Announcements",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'::jsonb");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Translations",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "Translations",
            table: "ResourceOptionValues");

        migrationBuilder.DropColumn(
            name: "Translations",
            table: "ResourceOptions");

        migrationBuilder.DropColumn(
            name: "Translations",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "Translations",
            table: "EventTemplates");

        migrationBuilder.DropColumn(
            name: "Translations",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "OptionNameTranslations",
            table: "BookingValues");

        migrationBuilder.DropColumn(
            name: "ValueNameTranslations",
            table: "BookingValues");

        migrationBuilder.DropColumn(
            name: "ResourceNameTranslations",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "Translations",
            table: "Announcements");
    }
}
