using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class SharedBookingFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BookingFieldAssignments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                FieldId = table.Column<int>(type: "integer", nullable: false),
                ResourceId = table.Column<int>(type: "integer", nullable: true),
                ResourceGroupId = table.Column<int>(type: "integer", nullable: true),
                Position = table.Column<int>(type: "integer", nullable: false),
                Required = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BookingFieldAssignments", x => x.Id);
                table.CheckConstraint("CK_BookingFieldAssignments_Owner", "(\"ResourceId\" IS NULL) <> (\"ResourceGroupId\" IS NULL)");
                table.ForeignKey(
                    name: "FK_BookingFieldAssignments_BookingFields_FieldId",
                    column: x => x.FieldId,
                    principalTable: "BookingFields",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BookingFieldAssignments_ResourceGroups_ResourceGroupId",
                    column: x => x.ResourceGroupId,
                    principalTable: "ResourceGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BookingFieldAssignments_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // One assignment per former field, with its owner, position and "required".
        migrationBuilder.Sql("""
            INSERT INTO "BookingFieldAssignments" ("FieldId", "ResourceId", "ResourceGroupId", "Position", "Required")
            SELECT "Id", "ResourceId", "ResourceGroupId", "Position", "Required" FROM "BookingFields";
            """);

        // Identical fields (same label, type, maximum length, choices, link, phase and giver) become the one with the lowest id.
        migrationBuilder.Sql("""
            CREATE TEMPORARY TABLE "FieldMerge" AS
            SELECT "Id", MIN("Id") OVER (PARTITION BY "Label", "Type", "MaxLength", "Choices", COALESCE("Url", ''), "Phase", "FilledBy") AS "Keep"
            FROM "BookingFields";

            UPDATE "BookingFieldAssignments" a SET "FieldId" = m."Keep" FROM "FieldMerge" m WHERE a."FieldId" = m."Id" AND m."Id" <> m."Keep";
            UPDATE "BookingFieldValues" v SET "FieldId" = m."Keep" FROM "FieldMerge" m WHERE v."FieldId" = m."Id" AND m."Id" <> m."Keep";
            DELETE FROM "BookingFields" f USING "FieldMerge" m WHERE f."Id" = m."Id" AND m."Id" <> m."Keep";
            DROP TABLE "FieldMerge";
            """);

        // A booking that answered two merged fields keeps one answer per side: a non-empty one first, then the lowest position.
        migrationBuilder.Sql("""
            DELETE FROM "BookingFieldValues" v USING "BookingFieldValues" w
            WHERE v."BookingId" = w."BookingId" AND v."FieldId" = w."FieldId" AND v."GivenBy" = w."GivenBy"
              AND (w."Value" = '', w."Position", w."Id") < (v."Value" = '', v."Position", v."Id");
            """);

        // Identical fields of one owner become one assignment at the first position, required if either was.
        migrationBuilder.Sql("""
            UPDATE "BookingFieldAssignments" a SET "Required" = d."Required"
            FROM (SELECT "FieldId", "ResourceId", "ResourceGroupId", bool_or("Required") AS "Required"
                  FROM "BookingFieldAssignments" GROUP BY "FieldId", "ResourceId", "ResourceGroupId") d
            WHERE a."FieldId" = d."FieldId" AND a."ResourceId" IS NOT DISTINCT FROM d."ResourceId"
              AND a."ResourceGroupId" IS NOT DISTINCT FROM d."ResourceGroupId";

            DELETE FROM "BookingFieldAssignments" a USING "BookingFieldAssignments" b
            WHERE a."FieldId" = b."FieldId" AND a."ResourceId" IS NOT DISTINCT FROM b."ResourceId"
              AND a."ResourceGroupId" IS NOT DISTINCT FROM b."ResourceGroupId" AND (b."Position", b."Id") < (a."Position", a."Id");

            UPDATE "BookingFieldAssignments" a SET "Position" = r."Position"
            FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "ResourceId", "ResourceGroupId" ORDER BY "Position", "Id") AS "Position"
                  FROM "BookingFieldAssignments") r
            WHERE a."Id" = r."Id";
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_BookingFields_ResourceGroups_ResourceGroupId",
            table: "BookingFields");

        migrationBuilder.DropForeignKey(
            name: "FK_BookingFields_Resources_ResourceId",
            table: "BookingFields");

        migrationBuilder.DropIndex(
            name: "IX_BookingFields_ResourceGroupId_Position",
            table: "BookingFields");

        migrationBuilder.DropIndex(
            name: "IX_BookingFields_ResourceId_Position",
            table: "BookingFields");

        migrationBuilder.DropCheckConstraint(
            name: "CK_BookingFields_Owner",
            table: "BookingFields");

        migrationBuilder.DropColumn(
            name: "Position",
            table: "BookingFields");

        migrationBuilder.DropColumn(
            name: "Required",
            table: "BookingFields");

        migrationBuilder.DropColumn(
            name: "ResourceGroupId",
            table: "BookingFields");

        migrationBuilder.DropColumn(
            name: "ResourceId",
            table: "BookingFields");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFieldAssignments_FieldId",
            table: "BookingFieldAssignments",
            column: "FieldId");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFieldAssignments_ResourceGroupId_FieldId",
            table: "BookingFieldAssignments",
            columns: new[] { "ResourceGroupId", "FieldId" },
            unique: true,
            filter: "\"ResourceGroupId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFieldAssignments_ResourceId_FieldId",
            table: "BookingFieldAssignments",
            columns: new[] { "ResourceId", "FieldId" },
            unique: true,
            filter: "\"ResourceId\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Position",
            table: "BookingFields",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<bool>(
            name: "Required",
            table: "BookingFields",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "ResourceGroupId",
            table: "BookingFields",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ResourceId",
            table: "BookingFields",
            type: "integer",
            nullable: true);

        // Each field goes back to its first assignment; shared fields are not split, unassigned fields are deleted (answers keep their text).
        migrationBuilder.Sql("""
            UPDATE "BookingFields" f SET "ResourceId" = a."ResourceId", "ResourceGroupId" = a."ResourceGroupId", "Position" = a."Position",
                "Required" = a."Required"
            FROM (SELECT DISTINCT ON ("FieldId") * FROM "BookingFieldAssignments" ORDER BY "FieldId", "Id") a
            WHERE f."Id" = a."FieldId";
            DELETE FROM "BookingFields" WHERE "ResourceId" IS NULL AND "ResourceGroupId" IS NULL;
            """);

        migrationBuilder.DropTable(
            name: "BookingFieldAssignments");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFields_ResourceGroupId_Position",
            table: "BookingFields",
            columns: new[] { "ResourceGroupId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_BookingFields_ResourceId_Position",
            table: "BookingFields",
            columns: new[] { "ResourceId", "Position" });

        migrationBuilder.AddCheckConstraint(
            name: "CK_BookingFields_Owner",
            table: "BookingFields",
            sql: "(\"ResourceId\" IS NULL) <> (\"ResourceGroupId\" IS NULL)");

        migrationBuilder.AddForeignKey(
            name: "FK_BookingFields_ResourceGroups_ResourceGroupId",
            table: "BookingFields",
            column: "ResourceGroupId",
            principalTable: "ResourceGroups",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_BookingFields_Resources_ResourceId",
            table: "BookingFields",
            column: "ResourceId",
            principalTable: "Resources",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
