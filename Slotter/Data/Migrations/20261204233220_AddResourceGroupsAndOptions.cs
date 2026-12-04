using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddResourceGroupsAndOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GroupId",
                table: "Resources",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ResourceGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResourceOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceOptions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResourceOptionAssignments",
                columns: table => new
                {
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false),
                    OptionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Required = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceOptionAssignments", x => new { x.ResourceId, x.OptionId });
                    table.ForeignKey(
                        name: "FK_ResourceOptionAssignments_ResourceOptions_OptionId",
                        column: x => x.OptionId,
                        principalTable: "ResourceOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResourceOptionAssignments_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResourceOptionValues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OptionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PricePerHour = table.Column<decimal>(type: "TEXT", precision: 9, scale: 2, nullable: false),
                    PriceMode = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    UsableByAll = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceOptionValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResourceOptionValues_ResourceOptions_OptionId",
                        column: x => x.OptionId,
                        principalTable: "ResourceOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResourceOptionValueRoles",
                columns: table => new
                {
                    ValueId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleId = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceOptionValueRoles", x => new { x.ValueId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_ResourceOptionValueRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResourceOptionValueRoles_ResourceOptionValues_ValueId",
                        column: x => x.ValueId,
                        principalTable: "ResourceOptionValues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Resources_GroupId",
                table: "Resources",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceGroups_NormalizedName",
                table: "ResourceGroups",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceOptionAssignments_OptionId",
                table: "ResourceOptionAssignments",
                column: "OptionId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceOptions_NormalizedName",
                table: "ResourceOptions",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceOptionValueRoles_RoleId",
                table: "ResourceOptionValueRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceOptionValues_OptionId_NormalizedName",
                table: "ResourceOptionValues",
                columns: new[] { "OptionId", "NormalizedName" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Resources_ResourceGroups_GroupId",
                table: "Resources",
                column: "GroupId",
                principalTable: "ResourceGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Materials become values of one option "Material". A name with different prices or modes on different
            // resources gets the resource name and id as suffix; the id keeps truncated names unique.
            migrationBuilder.Sql("""
                INSERT INTO ResourceOptions (Name, NormalizedName, Description)
                SELECT 'Material', 'MATERIAL', NULL WHERE EXISTS (SELECT 1 FROM ResourceMaterials);

                INSERT INTO ResourceOptionValues (OptionId, Name, NormalizedName, PricePerHour, PriceMode, UsableByAll)
                SELECT o.Id, MIN(m.Name), m.NormalizedName, MIN(m.PricePerHour), MIN(m.PriceMode), 1
                FROM ResourceMaterials m, ResourceOptions o
                WHERE o.NormalizedName = 'MATERIAL'
                GROUP BY m.NormalizedName
                HAVING COUNT(DISTINCT m.PricePerHour || '|' || m.PriceMode) = 1;

                INSERT INTO ResourceOptionValues (OptionId, Name, NormalizedName, PricePerHour, PriceMode, UsableByAll)
                SELECT o.Id, substr(m.Name, 1, 50) || ' (' || substr(r.Name, 1, 30) || ' #' || r.Id || ')',
                       substr(m.NormalizedName, 1, 50) || ' (' || substr(r.NormalizedName, 1, 30) || ' #' || r.Id || ')',
                       m.PricePerHour, m.PriceMode, 1
                FROM ResourceMaterials m
                JOIN Resources r ON r.Id = m.ResourceId
                JOIN ResourceOptions o ON o.NormalizedName = 'MATERIAL'
                WHERE m.NormalizedName IN (
                    SELECT NormalizedName FROM ResourceMaterials
                    GROUP BY NormalizedName
                    HAVING COUNT(DISTINCT PricePerHour || '|' || PriceMode) > 1);

                INSERT INTO ResourceOptionAssignments (ResourceId, OptionId, Required)
                SELECT r.Id, o.Id, r.MaterialRequired
                FROM Resources r
                JOIN ResourceOptions o ON o.NormalizedName = 'MATERIAL'
                WHERE EXISTS (SELECT 1 FROM ResourceMaterials m WHERE m.ResourceId = r.Id);

                DELETE FROM ResourceRoles WHERE Kind = 'SelfBooking';
                """);

            migrationBuilder.DropTable(
                name: "ResourceMaterials");

            migrationBuilder.DropColumn(
                name: "MaterialRequired",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "SelfBookingEveryone",
                table: "Resources");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Resources_ResourceGroups_GroupId",
                table: "Resources");

            migrationBuilder.DropTable(
                name: "ResourceGroups");

            migrationBuilder.DropTable(
                name: "ResourceOptionAssignments");

            migrationBuilder.DropTable(
                name: "ResourceOptionValueRoles");

            migrationBuilder.DropTable(
                name: "ResourceOptionValues");

            migrationBuilder.DropTable(
                name: "ResourceOptions");

            migrationBuilder.DropIndex(
                name: "IX_Resources_GroupId",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "GroupId",
                table: "Resources");

            migrationBuilder.AddColumn<bool>(
                name: "MaterialRequired",
                table: "Resources",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SelfBookingEveryone",
                table: "Resources",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ResourceMaterials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PriceMode = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    PricePerHour = table.Column<decimal>(type: "TEXT", precision: 9, scale: 2, nullable: false),
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceMaterials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResourceMaterials_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResourceMaterials_ResourceId_NormalizedName",
                table: "ResourceMaterials",
                columns: new[] { "ResourceId", "NormalizedName" },
                unique: true);
        }
    }
}
