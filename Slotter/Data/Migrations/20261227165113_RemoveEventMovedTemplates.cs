using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slotter.Data.Migrations;

/// <summary>Event dates are fixed, so the "event moved" email no longer exists; customized templates of it are removed.</summary>
public partial class RemoveEventMovedTemplates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM \"EmailTemplates\" WHERE \"Type\" = 'EventMoved';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Deleted templates are not restored; the default text applies.
    }
}
