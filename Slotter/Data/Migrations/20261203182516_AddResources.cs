using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations
{
    /// <inheritdoc />
    public partial class AddResources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Resources",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    PricePerHour = table.Column<decimal>(type: "TEXT", precision: 9, scale: 2, nullable: false),
                    Instances = table.Column<int>(type: "INTEGER", nullable: false),
                    SlotMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    MinDurationMinutes = table.Column<int>(type: "INTEGER", nullable: true),
                    DefaultScheduleId = table.Column<int>(type: "INTEGER", nullable: false),
                    EndRule = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    BookableByAll = table.Column<bool>(type: "INTEGER", nullable: false),
                    SelfBookingEveryone = table.Column<bool>(type: "INTEGER", nullable: false),
                    MaterialRequired = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Resources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Resources_OpeningHoursSchedules_DefaultScheduleId",
                        column: x => x.DefaultScheduleId,
                        principalTable: "OpeningHoursSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResourceMaterials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PricePerHour = table.Column<decimal>(type: "TEXT", precision: 9, scale: 2, nullable: false),
                    PriceMode = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false)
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

            migrationBuilder.CreateTable(
                name: "ResourceRoles",
                columns: table => new
                {
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleId = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceRoles", x => new { x.ResourceId, x.RoleId, x.Kind });
                    table.ForeignKey(
                        name: "FK_ResourceRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResourceRoles_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResourceRoleSchedules",
                columns: table => new
                {
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleId = table.Column<string>(type: "TEXT", nullable: false),
                    ScheduleId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceRoleSchedules", x => new { x.ResourceId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_ResourceRoleSchedules_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResourceRoleSchedules_OpeningHoursSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "OpeningHoursSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResourceRoleSchedules_Resources_ResourceId",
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

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRoles_RoleId",
                table: "ResourceRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRoleSchedules_RoleId",
                table: "ResourceRoleSchedules",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRoleSchedules_ScheduleId",
                table: "ResourceRoleSchedules",
                column: "ScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_Resources_DefaultScheduleId",
                table: "Resources",
                column: "DefaultScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_Resources_NormalizedName",
                table: "Resources",
                column: "NormalizedName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResourceMaterials");

            migrationBuilder.DropTable(
                name: "ResourceRoles");

            migrationBuilder.DropTable(
                name: "ResourceRoleSchedules");

            migrationBuilder.DropTable(
                name: "Resources");
        }
    }
}
