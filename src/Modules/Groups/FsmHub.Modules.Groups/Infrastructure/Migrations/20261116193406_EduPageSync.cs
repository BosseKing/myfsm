using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Groups.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EduPageSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_student_groups_edupage_id",
                schema: "groups",
                table: "student_groups");

            migrationBuilder.AddColumn<string>(
                name: "display_name",
                schema: "groups",
                table: "student_groups",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "edupage_year",
                schema: "groups",
                table: "student_groups",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "section",
                schema: "groups",
                table: "student_groups",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sync_runs",
                schema: "groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    trigger = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    succeeded = table.Column<bool>(type: "boolean", nullable: false),
                    guard_triggered = table.Column<bool>(type: "boolean", nullable: false),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    edupage_year = table.Column<int>(type: "integer", nullable: true),
                    timetable_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    received = table.Column<int>(type: "integer", nullable: false),
                    active_before = table.Column<int>(type: "integer", nullable: false),
                    created = table.Column<int>(type: "integer", nullable: false),
                    updated = table.Column<int>(type: "integer", nullable: false),
                    reactivated = table.Column<int>(type: "integer", nullable: false),
                    deactivated = table.Column<int>(type: "integer", nullable: false),
                    unchanged = table.Column<int>(type: "integer", nullable: false),
                    unparsed_names = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_runs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_edupage_year_edupage_id",
                schema: "groups",
                table: "student_groups",
                columns: new[] { "edupage_year", "edupage_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_sync_runs_finished_at",
                schema: "groups",
                table: "sync_runs",
                column: "finished_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sync_runs",
                schema: "groups");

            migrationBuilder.DropIndex(
                name: "ix_student_groups_edupage_year_edupage_id",
                schema: "groups",
                table: "student_groups");

            migrationBuilder.DropColumn(
                name: "display_name",
                schema: "groups",
                table: "student_groups");

            migrationBuilder.DropColumn(
                name: "edupage_year",
                schema: "groups",
                table: "student_groups");

            migrationBuilder.DropColumn(
                name: "section",
                schema: "groups",
                table: "student_groups");

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_edupage_id",
                schema: "groups",
                table: "student_groups",
                column: "edupage_id",
                unique: true);
        }
    }
}
