using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261227143840_ResourceGroupDefaults : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropPrimaryKey(
            name: "PK_ResourceRoles",
            table: "ResourceRoles");

        migrationBuilder.DropColumn(
            name: "Kind",
            table: "ResourceRoles");

        migrationBuilder.AlterColumn<int>(
            name: "DefaultScheduleId",
            table: "Resources",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AddColumn<int>(
            name: "Overrides",
            table: "Resources",
            type: "integer",
            nullable: false,
            defaultValue: -1);

        // -1 marks rows written before groups held the defaults; ResourceSettingsUpgrade converts them
        // after the migrations. New rows always carry a value.
        migrationBuilder.Sql("ALTER TABLE \"Resources\" ALTER COLUMN \"Overrides\" DROP DEFAULT;");

        migrationBuilder.AddColumn<bool>(
            name: "BookableByAll",
            table: "ResourceGroups",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<int>(
            name: "BufferAfterMinutes",
            table: "ResourceGroups",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "BufferBeforeMinutes",
            table: "ResourceGroups",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "CancellationDeadlineMinutes",
            table: "ResourceGroups",
            type: "integer",
            nullable: true,
            defaultValue: 1440);

        migrationBuilder.Sql("ALTER TABLE \"ResourceGroups\" ALTER COLUMN \"CancellationDeadlineMinutes\" DROP DEFAULT;");

        migrationBuilder.AddColumn<int>(
            name: "DefaultScheduleId",
            table: "ResourceGroups",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "EndRule",
            table: "ResourceGroups",
            type: "character varying(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "WithinOpeningHours");

        migrationBuilder.AddColumn<int>(
            name: "MinDurationMinutes",
            table: "ResourceGroups",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Price",
            table: "ResourceGroups",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "PriceUnit",
            table: "ResourceGroups",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Hour");

        migrationBuilder.AddColumn<int>(
            name: "SlotMinutes",
            table: "ResourceGroups",
            type: "integer",
            nullable: false,
            defaultValue: 30);

        migrationBuilder.AddPrimaryKey(
            name: "PK_ResourceRoles",
            table: "ResourceRoles",
            columns: new[] { "ResourceId", "RoleId" });

        migrationBuilder.CreateTable(
            name: "ResourceGroupRoles",
            columns: table => new
            {
                GroupId = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceGroupRoles", x => new { x.GroupId, x.RoleId });
                table.ForeignKey(
                    name: "FK_ResourceGroupRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResourceGroupRoles_ResourceGroups_GroupId",
                    column: x => x.GroupId,
                    principalTable: "ResourceGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResourceGroupRoleSchedules",
            columns: table => new
            {
                GroupId = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false),
                ScheduleId = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceGroupRoleSchedules", x => new { x.GroupId, x.RoleId });
                table.ForeignKey(
                    name: "FK_ResourceGroupRoleSchedules_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResourceGroupRoleSchedules_OpeningHoursSchedules_ScheduleId",
                    column: x => x.ScheduleId,
                    principalTable: "OpeningHoursSchedules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResourceGroupRoleSchedules_ResourceGroups_GroupId",
                    column: x => x.GroupId,
                    principalTable: "ResourceGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ResourceGroups_DefaultScheduleId",
            table: "ResourceGroups",
            column: "DefaultScheduleId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceGroupRoles_RoleId",
            table: "ResourceGroupRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceGroupRoleSchedules_RoleId",
            table: "ResourceGroupRoleSchedules",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceGroupRoleSchedules_ScheduleId",
            table: "ResourceGroupRoleSchedules",
            column: "ScheduleId");

        migrationBuilder.AddForeignKey(
            name: "FK_ResourceGroups_OpeningHoursSchedules_DefaultScheduleId",
            table: "ResourceGroups",
            column: "DefaultScheduleId",
            principalTable: "OpeningHoursSchedules",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Lossy: resources that take settings from their group keep no values of their own.
        migrationBuilder.DropForeignKey(
            name: "FK_ResourceGroups_OpeningHoursSchedules_DefaultScheduleId",
            table: "ResourceGroups");

        migrationBuilder.DropTable(
            name: "ResourceGroupRoles");

        migrationBuilder.DropTable(
            name: "ResourceGroupRoleSchedules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_ResourceRoles",
            table: "ResourceRoles");

        migrationBuilder.DropIndex(
            name: "IX_ResourceGroups_DefaultScheduleId",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "Overrides",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "BookableByAll",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "BufferAfterMinutes",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "BufferBeforeMinutes",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "CancellationDeadlineMinutes",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "DefaultScheduleId",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "EndRule",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "MinDurationMinutes",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "Price",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "PriceUnit",
            table: "ResourceGroups");

        migrationBuilder.DropColumn(
            name: "SlotMinutes",
            table: "ResourceGroups");

        migrationBuilder.AlterColumn<int>(
            name: "DefaultScheduleId",
            table: "Resources",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Kind",
            table: "ResourceRoles",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Access");

        migrationBuilder.AddPrimaryKey(
            name: "PK_ResourceRoles",
            table: "ResourceRoles",
            columns: new[] { "ResourceId", "RoleId", "Kind" });
    }
}
