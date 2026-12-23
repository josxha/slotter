using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddEmailTemplates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EmailTemplates",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Culture = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                BodyHtml = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                ActionLabel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmailTemplates", x => x.Id);
            });

        // Adds the new section only to an unchanged default schedule; a schedule the operator changed keeps its sections.
        migrationBuilder.Sql(
            "UPDATE \"BackupSchedules\" SET \"Sections\" = 'Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements,EmailTemplates' WHERE \"Id\" = 1 AND \"Sections\" = 'Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements';");

        migrationBuilder.CreateIndex(
            name: "IX_EmailTemplates_Type_Culture",
            table: "EmailTemplates",
            columns: new[] { "Type", "Culture" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EmailTemplates");

        migrationBuilder.Sql(
            "UPDATE \"BackupSchedules\" SET \"Sections\" = trim(both ',' from regexp_replace(\"Sections\", '(^|,)EmailTemplates(?=,|$)', '', 'g')) WHERE \"Id\" = 1;");
    }
}
