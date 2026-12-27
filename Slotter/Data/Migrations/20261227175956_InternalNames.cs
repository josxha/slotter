using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <summary>Options get an optional display name; booking fields get a unique internal name, filled from their label.</summary>
public partial class InternalNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DisplayName",
            table: "ResourceOptions",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "BookingFields",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "NormalizedName",
            table: "BookingFields",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        // Name = trimmed label (at most 100 characters); taken names get " (2)", " (3)" … in id order, as BookingFieldNames.Unique does for
        // older backups. UPPER follows the database collation; with the default UTF-8 locale it matches Resource.Normalize (ToUpperInvariant).
        migrationBuilder.Sql("""
            DO $$
            DECLARE
                f RECORD;
                base TEXT;
                candidate TEXT;
                i INT;
            BEGIN
                FOR f IN SELECT "Id", "Label" FROM "BookingFields" ORDER BY "Id" LOOP
                    base := RTRIM(LEFT(BTRIM(f."Label"), 100));
                    candidate := base;
                    i := 2;
                    WHILE EXISTS (SELECT 1 FROM "BookingFields" WHERE "NormalizedName" = UPPER(candidate)) LOOP
                        candidate := RTRIM(LEFT(base, 100 - LENGTH(' (' || i || ')'))) || ' (' || i || ')';
                        i := i + 1;
                    END LOOP;
                    UPDATE "BookingFields" SET "Name" = candidate, "NormalizedName" = UPPER(candidate) WHERE "Id" = f."Id";
                END LOOP;
            END $$;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_BookingFields_NormalizedName",
            table: "BookingFields",
            column: "NormalizedName",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_BookingFields_NormalizedName",
            table: "BookingFields");

        migrationBuilder.DropColumn(
            name: "DisplayName",
            table: "ResourceOptions");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "BookingFields");

        migrationBuilder.DropColumn(
            name: "NormalizedName",
            table: "BookingFields");
    }
}
