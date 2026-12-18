using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Migrations;

/// <inheritdoc />
public partial class OneResourcePerBooking : Migration
{
    /// <summary>
    /// Moves the resource of each booking from its single item onto the booking. Bookings with several (or no) resources are deleted,
    /// with their history, attributes and values (one-time exception to data migration, see decision 044).
    /// </summary>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM "Bookings" b
            WHERE (SELECT count(*) FROM "BookingItems" i WHERE i."BookingId" = b."Id") <> 1;
            """);

        migrationBuilder.AddColumn<decimal>(
            name: "PricePerHour",
            table: "Bookings",
            type: "numeric(9,2)",
            precision: 9,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<int>(
            name: "ResourceId",
            table: "Bookings",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "ResourceName",
            table: "Bookings",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "BookingValues",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                BookingId = table.Column<int>(type: "integer", nullable: false),
                ValueId = table.Column<int>(type: "integer", nullable: true),
                OptionName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                ValueName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PricePerHour = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: false),
                PriceMode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BookingValues", x => x.Id);
                table.ForeignKey(
                    name: "FK_BookingValues_Bookings_BookingId",
                    column: x => x.BookingId,
                    principalTable: "Bookings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BookingValues_ResourceOptionValues_ValueId",
                    column: x => x.ValueId,
                    principalTable: "ResourceOptionValues",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.Sql("""
            UPDATE "Bookings" b
            SET "ResourceId" = i."ResourceId", "ResourceName" = i."ResourceName", "PricePerHour" = i."PricePerHour"
            FROM "BookingItems" i
            WHERE i."BookingId" = b."Id";

            INSERT INTO "BookingValues" ("BookingId", "ValueId", "OptionName", "ValueName", "PricePerHour", "PriceMode")
            SELECT i."BookingId", v."ValueId", v."OptionName", v."ValueName", v."PricePerHour", v."PriceMode"
            FROM "BookingItemValues" v
            JOIN "BookingItems" i ON i."Id" = v."BookingItemId"
            ORDER BY v."Id";
            """);

        migrationBuilder.DropTable(
            name: "BookingItemValues");

        migrationBuilder.DropTable(
            name: "BookingItems");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_ResourceId",
            table: "Bookings",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_BookingValues_BookingId",
            table: "BookingValues",
            column: "BookingId");

        migrationBuilder.CreateIndex(
            name: "IX_BookingValues_ValueId",
            table: "BookingValues",
            column: "ValueId");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Resources_ResourceId",
            table: "Bookings",
            column: "ResourceId",
            principalTable: "Resources",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <summary>Not supported: bookings with several resources are gone, and the old model cannot be restored.</summary>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Downgrading below OneResourcePerBooking is not supported; restore a backup instead.");
}
