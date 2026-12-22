using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class _20261222111035_AddMaterials : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Materials",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Unit = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Price = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Offered = table.Column<bool>(type: "boolean", nullable: false),
                Stock = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Materials", x => x.Id);
                table.CheckConstraint("CK_Materials_Stock", "\"Stock\" >= 0");
            });

        migrationBuilder.CreateTable(
            name: "MaterialSales",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SoldAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                SoldById = table.Column<string>(type: "text", nullable: true),
                BuyerId = table.Column<string>(type: "text", nullable: true),
                Purpose = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CancelledById = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaterialSales", x => x.Id);
                table.ForeignKey(
                    name: "FK_MaterialSales_AspNetUsers_BuyerId",
                    column: x => x.BuyerId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_MaterialSales_AspNetUsers_CancelledById",
                    column: x => x.CancelledById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_MaterialSales_AspNetUsers_SoldById",
                    column: x => x.SoldById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "Stocktakings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                StartedById = table.Column<string>(type: "text", nullable: true),
                CompletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CompletedById = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Stocktakings", x => x.Id);
                table.ForeignKey(
                    name: "FK_Stocktakings_AspNetUsers_CompletedById",
                    column: x => x.CompletedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Stocktakings_AspNetUsers_StartedById",
                    column: x => x.StartedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "MaterialSaleLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                SaleId = table.Column<int>(type: "integer", nullable: false),
                MaterialId = table.Column<int>(type: "integer", nullable: false),
                MaterialName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Unit = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaterialSaleLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_MaterialSaleLines_MaterialSales_SaleId",
                    column: x => x.SaleId,
                    principalTable: "MaterialSales",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_MaterialSaleLines_Materials_MaterialId",
                    column: x => x.MaterialId,
                    principalTable: "Materials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockMovements",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                MaterialId = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                StockAfter = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ById = table.Column<string>(type: "text", nullable: true),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                SaleId = table.Column<int>(type: "integer", nullable: true),
                StocktakingId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockMovements_AspNetUsers_ById",
                    column: x => x.ById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_StockMovements_MaterialSales_SaleId",
                    column: x => x.SaleId,
                    principalTable: "MaterialSales",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_StockMovements_Materials_MaterialId",
                    column: x => x.MaterialId,
                    principalTable: "Materials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockMovements_Stocktakings_StocktakingId",
                    column: x => x.StocktakingId,
                    principalTable: "Stocktakings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "StocktakingLines",
            columns: table => new
            {
                StocktakingId = table.Column<int>(type: "integer", nullable: false),
                MaterialId = table.Column<int>(type: "integer", nullable: false),
                Counted = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                StockAtCount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StocktakingLines", x => new { x.StocktakingId, x.MaterialId });
                table.ForeignKey(
                    name: "FK_StocktakingLines_Materials_MaterialId",
                    column: x => x.MaterialId,
                    principalTable: "Materials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StocktakingLines_Stocktakings_StocktakingId",
                    column: x => x.StocktakingId,
                    principalTable: "Stocktakings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Only the unchanged default gets the new section; a schedule set by an administrator stays as it is.
        migrationBuilder.Sql("""
            UPDATE "BackupSchedules" SET "Sections" = 'Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements,Materials'
            WHERE "Sections" = 'Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements';
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Materials_NormalizedName",
            table: "Materials",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MaterialSaleLines_MaterialId",
            table: "MaterialSaleLines",
            column: "MaterialId");

        migrationBuilder.CreateIndex(
            name: "IX_MaterialSaleLines_SaleId",
            table: "MaterialSaleLines",
            column: "SaleId");

        migrationBuilder.CreateIndex(
            name: "IX_MaterialSales_BuyerId",
            table: "MaterialSales",
            column: "BuyerId");

        migrationBuilder.CreateIndex(
            name: "IX_MaterialSales_CancelledById",
            table: "MaterialSales",
            column: "CancelledById");

        migrationBuilder.CreateIndex(
            name: "IX_MaterialSales_SoldAt",
            table: "MaterialSales",
            column: "SoldAt");

        migrationBuilder.CreateIndex(
            name: "IX_MaterialSales_SoldById",
            table: "MaterialSales",
            column: "SoldById");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_ById",
            table: "StockMovements",
            column: "ById");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_MaterialId",
            table: "StockMovements",
            column: "MaterialId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_SaleId",
            table: "StockMovements",
            column: "SaleId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_StocktakingId",
            table: "StockMovements",
            column: "StocktakingId");

        migrationBuilder.CreateIndex(
            name: "IX_StocktakingLines_MaterialId",
            table: "StocktakingLines",
            column: "MaterialId");

        migrationBuilder.CreateIndex(
            name: "IX_Stocktakings_CompletedAt",
            table: "Stocktakings",
            column: "CompletedAt",
            unique: true,
            filter: "\"CompletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_Stocktakings_CompletedById",
            table: "Stocktakings",
            column: "CompletedById");

        migrationBuilder.CreateIndex(
            name: "IX_Stocktakings_StartedById",
            table: "Stocktakings",
            column: "StartedById");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MaterialSaleLines");

        migrationBuilder.DropTable(
            name: "StockMovements");

        migrationBuilder.DropTable(
            name: "StocktakingLines");

        migrationBuilder.DropTable(
            name: "MaterialSales");

        migrationBuilder.DropTable(
            name: "Materials");

        migrationBuilder.DropTable(
            name: "Stocktakings");

        migrationBuilder.Sql("""
            UPDATE "BackupSchedules" SET "Sections" = 'Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements'
            WHERE "Sections" = 'Roles,Users,Resources,BlockedTimes,Events,Bookings,Announcements,Materials';
            """);
    }
}
