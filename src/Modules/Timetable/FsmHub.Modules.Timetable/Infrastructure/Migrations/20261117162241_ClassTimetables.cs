using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Timetable.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ClassTimetables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "timetable_versions",
                schema: "timetable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edupage_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    label = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    edupage_year = table.Column<int>(type: "integer", nullable: true),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: true),
                    valid_to = table.Column<DateOnly>(type: "date", nullable: true),
                    week_anchor = table.Column<DateOnly>(type: "date", nullable: false),
                    parity_inverted = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    applied_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    forced_by_admin = table.Column<bool>(type: "boolean", nullable: false),
                    session_count = table.Column<int>(type: "integer", nullable: false),
                    class_count = table.Column<int>(type: "integer", nullable: false),
                    previous_session_count = table.Column<int>(type: "integer", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    content_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timetable_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "timetable_periods",
                schema: "timetable",
                columns: table => new
                {
                    version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timetable_periods", x => new { x.version_id, x.number });
                    table.ForeignKey(
                        name: "fk_timetable_periods_timetable_versions_version_id",
                        column: x => x.version_id,
                        principalSchema: "timetable",
                        principalTable: "timetable_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "timetable_sessions",
                schema: "timetable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edupage_card_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    edupage_lesson_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    day = table.Column<int>(type: "integer", nullable: false),
                    start_period = table.Column<int>(type: "integer", nullable: false),
                    end_period = table.Column<int>(type: "integer", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    weeks = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    subject = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    teachers = table.Column<List<string>>(type: "text[]", nullable: false),
                    rooms = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timetable_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_timetable_sessions_timetable_versions_version_id",
                        column: x => x.version_id,
                        principalSchema: "timetable",
                        principalTable: "timetable_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "timetable_session_classes",
                schema: "timetable",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    class_edupage_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subgroup = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timetable_session_classes", x => new { x.session_id, x.class_edupage_id });
                    table.ForeignKey(
                        name: "fk_timetable_session_classes_timetable_sessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "timetable",
                        principalTable: "timetable_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_session_classes_version_id_class_edupage_id",
                schema: "timetable",
                table: "timetable_session_classes",
                columns: new[] { "version_id", "class_edupage_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_sessions_version_id",
                schema: "timetable",
                table: "timetable_sessions",
                column: "version_id");

            migrationBuilder.CreateIndex(
                name: "ix_timetable_versions_status",
                schema: "timetable",
                table: "timetable_versions",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "timetable_periods",
                schema: "timetable");

            migrationBuilder.DropTable(
                name: "timetable_session_classes",
                schema: "timetable");

            migrationBuilder.DropTable(
                name: "timetable_sessions",
                schema: "timetable");

            migrationBuilder.DropTable(
                name: "timetable_versions",
                schema: "timetable");
        }
    }
}
