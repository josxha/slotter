using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "OpeningHoursSchedules",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "OpeningHoursSchedules");
        }
    }
}
