using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Groups.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "groups");

            migrationBuilder.CreateTable(
                name: "student_groups",
                schema: "groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edupage_year = table.Column<int>(type: "integer", nullable: true),
                    edupage_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    full_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    display_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    program = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    level = table.Column<short>(type: "smallint", nullable: true),
                    section = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    td = table.Column<short>(type: "smallint", nullable: true),
                    tp = table.Column<short>(type: "smallint", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deactivated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_synced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_groups", x => x.id);
                });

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
                    unparsed_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    academic_year_changed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    previous_edupage_year = table.Column<int>(type: "integer", nullable: true),
                    students_flagged_for_reselection = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    students_reassigned = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    reassigned_groups = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    groups_without_replacement = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]")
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
                name: "ix_student_groups_is_active",
                schema: "groups",
                table: "student_groups",
                column: "is_active",
                filter: "is_active");

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_program_level_td_tp",
                schema: "groups",
                table: "student_groups",
                columns: new[] { "program", "level", "td", "tp" });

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
                name: "student_groups",
                schema: "groups");

            migrationBuilder.DropTable(
                name: "sync_runs",
                schema: "groups");
        }
    }
}
