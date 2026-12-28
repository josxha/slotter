using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Slotter.Data.Migrations;

/// <inheritdoc />
public partial class AddQuizzes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "RequiredQuizId",
            table: "EventTemplates",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RequiredQuizId",
            table: "Events",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "QuestionPools",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                ChangedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuestionPools", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Quizzes",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                PassMark = table.Column<int>(type: "integer", nullable: false),
                AttemptLimit = table.Column<int>(type: "integer", nullable: true),
                WaitMinutes = table.Column<int>(type: "integer", nullable: true),
                ValidityMinutes = table.Column<int>(type: "integer", nullable: true),
                ChangedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Quizzes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "QuizQuestions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PoolId = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Parts = table.Column<string>(type: "jsonb", nullable: false),
                Choices = table.Column<string>(type: "jsonb", nullable: false),
                ChangedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuizQuestions", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuizQuestions_QuestionPools_PoolId",
                    column: x => x.PoolId,
                    principalTable: "QuestionPools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "QuizAttempts",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                QuizId = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                SubmittedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                PassMark = table.Column<int>(type: "integer", nullable: false),
                Score = table.Column<int>(type: "integer", nullable: true),
                Passed = table.Column<bool>(type: "boolean", nullable: false),
                Questions = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuizAttempts", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuizAttempts_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_QuizAttempts_Quizzes_QuizId",
                    column: x => x.QuizId,
                    principalTable: "Quizzes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "QuizPools",
            columns: table => new
            {
                QuizId = table.Column<int>(type: "integer", nullable: false),
                PoolId = table.Column<int>(type: "integer", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                QuestionCount = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuizPools", x => new { x.QuizId, x.PoolId });
                table.ForeignKey(
                    name: "FK_QuizPools_QuestionPools_PoolId",
                    column: x => x.PoolId,
                    principalTable: "QuestionPools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QuizPools_Quizzes_QuizId",
                    column: x => x.QuizId,
                    principalTable: "Quizzes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.UpdateData(
            table: "BackupSchedules",
            keyColumn: "Id",
            keyValue: 1,
            column: "Sections",
            value: "Roles,Users,Resources,Budgets,BlockedTimes,Quizzes,Events,Bookings,Wallets,Announcements,EmailTemplates,Wiki,Projects");

        migrationBuilder.CreateIndex(
            name: "IX_EventTemplates_RequiredQuizId",
            table: "EventTemplates",
            column: "RequiredQuizId");

        migrationBuilder.CreateIndex(
            name: "IX_Events_RequiredQuizId",
            table: "Events",
            column: "RequiredQuizId");

        migrationBuilder.CreateIndex(
            name: "IX_QuestionPools_Name",
            table: "QuestionPools",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuizAttempts_Open",
            table: "QuizAttempts",
            columns: new[] { "QuizId", "UserId" },
            unique: true,
            filter: "\"SubmittedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_QuizAttempts_QuizId_UserId",
            table: "QuizAttempts",
            columns: new[] { "QuizId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_QuizAttempts_UserId",
            table: "QuizAttempts",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_QuizPools_PoolId",
            table: "QuizPools",
            column: "PoolId");

        migrationBuilder.CreateIndex(
            name: "IX_QuizQuestions_PoolId",
            table: "QuizQuestions",
            column: "PoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Quizzes_Name",
            table: "Quizzes",
            column: "Name",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Events_Quizzes_RequiredQuizId",
            table: "Events",
            column: "RequiredQuizId",
            principalTable: "Quizzes",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_EventTemplates_Quizzes_RequiredQuizId",
            table: "EventTemplates",
            column: "RequiredQuizId",
            principalTable: "Quizzes",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Events_Quizzes_RequiredQuizId",
            table: "Events");

        migrationBuilder.DropForeignKey(
            name: "FK_EventTemplates_Quizzes_RequiredQuizId",
            table: "EventTemplates");

        migrationBuilder.DropTable(
            name: "QuizAttempts");

        migrationBuilder.DropTable(
            name: "QuizPools");

        migrationBuilder.DropTable(
            name: "QuizQuestions");

        migrationBuilder.DropTable(
            name: "Quizzes");

        migrationBuilder.DropTable(
            name: "QuestionPools");

        migrationBuilder.DropIndex(
            name: "IX_EventTemplates_RequiredQuizId",
            table: "EventTemplates");

        migrationBuilder.DropIndex(
            name: "IX_Events_RequiredQuizId",
            table: "Events");

        migrationBuilder.DropColumn(
            name: "RequiredQuizId",
            table: "EventTemplates");

        migrationBuilder.DropColumn(
            name: "RequiredQuizId",
            table: "Events");

        migrationBuilder.UpdateData(
            table: "BackupSchedules",
            keyColumn: "Id",
            keyValue: 1,
            column: "Sections",
            value: "Roles,Users,Resources,Budgets,BlockedTimes,Events,Bookings,Wallets,Announcements,EmailTemplates,Wiki,Projects");
    }
}
