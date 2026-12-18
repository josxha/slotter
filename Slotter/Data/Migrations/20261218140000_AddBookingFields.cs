using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddBookingFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "CompletedAt",
            table: "Bookings",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CompletedById",
            table: "Bookings",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "BookingFields",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ResourceId = table.Column<int>(type: "integer", nullable: true),
                ResourceGroupId = table.Column<int>(type: "integer", nullable: true),
                Position = table.Column<int>(type: "integer", nullable: false),
                Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Required = table.Column<bool>(type: "boolean", nullable: false),
                MaxLength = table.Column<int>(type: "integer", nullable: false),
                Choices = table.Column<string>(type: "text", nullable: false),
                Url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Phase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                FilledBy = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BookingFields", x => x.Id);
                table.CheckConstraint("CK_BookingFields_Owner", "(\"ResourceId\" IS NULL) <> (\"ResourceGroupId\" IS NULL)");
                table.ForeignKey(
                    name: "FK_BookingFields_ResourceGroups_ResourceGroupId",
                    column: x => x.ResourceGroupId,
                    principalTable: "ResourceGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BookingFields_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BookingFieldValues",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                BookingId = table.Column<int>(type: "integer", nullable: false),
                FieldId = table.Column<int>(type: "integer", nullable: true),
                Position = table.Column<int>(type: "integer", nullable: false),
                Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Value = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                Items = table.Column<string>(type: "text", nullable: false),
                Phase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                FilledBy = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GivenBy = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GivenById = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BookingFieldValues", x => x.Id);
                table.ForeignKey(
                    name: "FK_BookingFieldValues_AspNetUsers_GivenById",
                    column: x => x.GivenById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_BookingFieldValues_BookingFields_FieldId",
                    column: x => x.FieldId,
                    principalTable: "BookingFields",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_BookingFieldValues_Bookings_BookingId",
                    column: x => x.BookingId,
                    principalTable: "Bookings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_CompletedById",
            table: "Bookings",
            column: "CompletedById");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFields_ResourceGroupId_Position",
            table: "BookingFields",
            columns: new[] { "ResourceGroupId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_BookingFields_ResourceId_Position",
            table: "BookingFields",
            columns: new[] { "ResourceId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_BookingFieldValues_BookingId",
            table: "BookingFieldValues",
            column: "BookingId");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFieldValues_FieldId",
            table: "BookingFieldValues",
            column: "FieldId");

        migrationBuilder.CreateIndex(
            name: "IX_BookingFieldValues_GivenById",
            table: "BookingFieldValues",
            column: "GivenById");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_AspNetUsers_CompletedById",
            table: "Bookings",
            column: "CompletedById",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_AspNetUsers_CompletedById",
            table: "Bookings");

        migrationBuilder.DropTable(
            name: "BookingFieldValues");

        migrationBuilder.DropTable(
            name: "BookingFields");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_CompletedById",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "CompletedAt",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "CompletedById",
            table: "Bookings");
    }
}
