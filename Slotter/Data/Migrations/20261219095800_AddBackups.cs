using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddBackups : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BackupOrigins",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                SourceInstanceId = table.Column<Guid>(type: "uuid", nullable: false),
                Table = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SourceKey = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                LocalKey = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackupOrigins", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BackupRuns",
            columns: table => new
            {
                ScheduledFor = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackupRuns", x => x.ScheduledFor);
            });

        migrationBuilder.CreateTable(
            name: "BackupSchedules",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Frequency = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                IntervalHours = table.Column<int>(type: "integer", nullable: false),
                Time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                Weekday = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Sections = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                WithoutSecrets = table.Column<bool>(type: "boolean", nullable: false),
                KeepLast = table.Column<int>(type: "integer", nullable: false),
                MaxAgeDays = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackupSchedules", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InstanceSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                InstanceId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstanceSettings", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "BackupSchedules",
            columns: new[] { "Id", "Frequency", "IntervalHours", "KeepLast", "MaxAgeDays", "Sections", "Time", "Weekday", "WithoutSecrets" },
            values: new object[] { 1, "Off", 24, 14, null, "Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements", new TimeOnly(3, 0, 0), "Sunday", false });

        migrationBuilder.CreateIndex(
            name: "IX_BackupOrigins_SourceInstanceId_Table_SourceKey",
            table: "BackupOrigins",
            columns: new[] { "SourceInstanceId", "Table", "SourceKey" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BackupOrigins");

        migrationBuilder.DropTable(
            name: "BackupRuns");

        migrationBuilder.DropTable(
            name: "BackupSchedules");

        migrationBuilder.DropTable(
            name: "InstanceSettings");
    }
}
