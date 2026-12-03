using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations
{
    /// <inheritdoc />
    public partial class AddOpeningHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OpeningHoursSchedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    ValidUntil = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    ParentScheduleId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpeningHoursSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpeningHoursSchedules_OpeningHoursSchedules_ParentScheduleId",
                        column: x => x.ParentScheduleId,
                        principalTable: "OpeningHoursSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OpeningHoursExceptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ScheduleId = table.Column<int>(type: "INTEGER", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    IsClosed = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpeningHoursExceptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpeningHoursExceptions_OpeningHoursSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "OpeningHoursSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpeningHoursWeeklyWindows",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ScheduleId = table.Column<int>(type: "INTEGER", nullable: false),
                    DayOfWeek = table.Column<int>(type: "INTEGER", nullable: false),
                    StartMinute = table.Column<int>(type: "INTEGER", nullable: false),
                    EndMinute = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpeningHoursWeeklyWindows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpeningHoursWeeklyWindows_OpeningHoursSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "OpeningHoursSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpeningHoursExceptionWindows",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExceptionId = table.Column<int>(type: "INTEGER", nullable: false),
                    StartMinute = table.Column<int>(type: "INTEGER", nullable: false),
                    EndMinute = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpeningHoursExceptionWindows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpeningHoursExceptionWindows_OpeningHoursExceptions_ExceptionId",
                        column: x => x.ExceptionId,
                        principalTable: "OpeningHoursExceptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OpeningHoursExceptions_ScheduleId",
                table: "OpeningHoursExceptions",
                column: "ScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_OpeningHoursExceptionWindows_ExceptionId",
                table: "OpeningHoursExceptionWindows",
                column: "ExceptionId");

            migrationBuilder.CreateIndex(
                name: "IX_OpeningHoursSchedules_NormalizedName",
                table: "OpeningHoursSchedules",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OpeningHoursSchedules_ParentScheduleId",
                table: "OpeningHoursSchedules",
                column: "ParentScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_OpeningHoursWeeklyWindows_ScheduleId",
                table: "OpeningHoursWeeklyWindows",
                column: "ScheduleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OpeningHoursExceptionWindows");

            migrationBuilder.DropTable(
                name: "OpeningHoursWeeklyWindows");

            migrationBuilder.DropTable(
                name: "OpeningHoursExceptions");

            migrationBuilder.DropTable(
                name: "OpeningHoursSchedules");
        }
    }
}
