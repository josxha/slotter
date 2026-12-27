using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddBudgets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BudgetId",
            table: "Payments",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BudgetId",
            table: "Events",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BudgetId",
            table: "EventRegistrations",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BudgetPurpose",
            table: "EventRegistrations",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BudgetId",
            table: "Bookings",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BudgetPurpose",
            table: "Bookings",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Budgets",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                OwnerId = table.Column<string>(type: "text", nullable: true),
                CreatedById = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(11,2)", precision: 11, scale: 2, nullable: false),
                FirstDay = table.Column<DateOnly>(type: "date", nullable: false),
                LastDay = table.Column<DateOnly>(type: "date", nullable: false),
                MayOverdraw = table.Column<bool>(type: "boolean", nullable: false),
                PurposeMode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Budgets", x => x.Id);
                table.ForeignKey(
                    name: "FK_Budgets_AspNetUsers_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Budgets_AspNetUsers_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "BudgetChanges",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                BudgetId = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ActorId = table.Column<string>(type: "text", nullable: true),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Fields = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BudgetChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_BudgetChanges_AspNetUsers_ActorId",
                    column: x => x.ActorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_BudgetChanges_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BudgetMembers",
            columns: table => new
            {
                BudgetId = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BudgetMembers", x => new { x.BudgetId, x.UserId });
                table.ForeignKey(
                    name: "FK_BudgetMembers_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BudgetMembers_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Bookings and events depend on budgets: schedules with one of them get the new section after resources.
        migrationBuilder.Sql(
            "UPDATE \"BackupSchedules\" SET \"Sections\" = regexp_replace(\"Sections\", '(^|,)Resources(,|$)', '\\1Resources,Budgets\\2') " +
            "WHERE \"Sections\" ~ '(^|,)(Bookings|Events)(,|$)' AND \"Sections\" !~ '(^|,)Budgets(,|$)';");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_BudgetId",
            table: "Payments",
            column: "BudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_Events_BudgetId",
            table: "Events",
            column: "BudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_EventRegistrations_BudgetId",
            table: "EventRegistrations",
            column: "BudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_BudgetId",
            table: "Bookings",
            column: "BudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_BudgetChanges_ActorId",
            table: "BudgetChanges",
            column: "ActorId");

        migrationBuilder.CreateIndex(
            name: "IX_BudgetChanges_BudgetId",
            table: "BudgetChanges",
            column: "BudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_BudgetMembers_UserId",
            table: "BudgetMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Budgets_CreatedById",
            table: "Budgets",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Budgets_OwnerId",
            table: "Budgets",
            column: "OwnerId");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Budgets_BudgetId",
            table: "Bookings",
            column: "BudgetId",
            principalTable: "Budgets",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventRegistrations_Budgets_BudgetId",
            table: "EventRegistrations",
            column: "BudgetId",
            principalTable: "Budgets",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Events_Budgets_BudgetId",
            table: "Events",
            column: "BudgetId",
            principalTable: "Budgets",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Payments_Budgets_BudgetId",
            table: "Payments",
            column: "BudgetId",
            principalTable: "Budgets",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Budgets_BudgetId",
            table: "Bookings");

        migrationBuilder.DropForeignKey(
            name: "FK_EventRegistrations_Budgets_BudgetId",
            table: "EventRegistrations");

        migrationBuilder.DropForeignKey(
            name: "FK_Events_Budgets_BudgetId",
            table: "Events");

        migrationBuilder.DropForeignKey(
            name: "FK_Payments_Budgets_BudgetId",
            table: "Payments");

        migrationBuilder.DropTable(
            name: "BudgetChanges");

        migrationBuilder.DropTable(
            name: "BudgetMembers");

        migrationBuilder.DropTable(
            name: "Budgets");

        migrationBuilder.DropIndex(
            name: "IX_Payments_BudgetId",
            table: "Payments");

        migrationBuilder.DropIndex(
            name: "IX_Events_BudgetId",
            table: "Events");

        migrationBuilder.DropIndex(
            name: "IX_EventRegistrations_BudgetId",
            table: "EventRegistrations");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_BudgetId",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "BudgetId",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "BudgetId",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "BudgetId",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "BudgetPurpose",
            table: "EventRegistrations");

        migrationBuilder.DropColumn(
            name: "BudgetId",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "BudgetPurpose",
            table: "Bookings");

        migrationBuilder.Sql(
            "UPDATE \"BackupSchedules\" SET \"Sections\" = trim(both ',' from regexp_replace(\"Sections\", '(^|,)Budgets(?=,|$)', '', 'g'));");
    }
}
