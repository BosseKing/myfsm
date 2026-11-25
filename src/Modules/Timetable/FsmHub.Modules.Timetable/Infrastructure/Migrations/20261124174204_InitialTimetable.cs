using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Timetable.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialTimetable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "timetable");

            migrationBuilder.CreateTable(
                name: "closures",
                schema: "timetable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_closures", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "room_favorites",
                schema: "timetable",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_favorites", x => new { x.user_id, x.room_key });
                });

            migrationBuilder.CreateTable(
                name: "room_reports",
                schema: "timetable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    period = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_reports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "rooms",
                schema: "timetable",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    edupage_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    auto_building = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    auto_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    auto_floor = table.Column<int>(type: "integer", nullable: true),
                    building = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    floor = table.Column<int>(type: "integer", nullable: true),
                    capacity = table.Column<int>(type: "integer", nullable: true),
                    hidden = table.Column<bool>(type: "boolean", nullable: false),
                    admin_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    admin_updated_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rooms", x => x.key);
                });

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
                name: "ix_closures_start_date_end_date",
                schema: "timetable",
                table: "closures",
                columns: new[] { "start_date", "end_date" });

            migrationBuilder.CreateIndex(
                name: "ix_room_reports_date_period",
                schema: "timetable",
                table: "room_reports",
                columns: new[] { "date", "period" });

            migrationBuilder.CreateIndex(
                name: "ix_room_reports_room_key_user_id_date_period",
                schema: "timetable",
                table: "room_reports",
                columns: new[] { "room_key", "user_id", "date", "period" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_room_reports_user_id_date",
                schema: "timetable",
                table: "room_reports",
                columns: new[] { "user_id", "date" });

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
                name: "closures",
                schema: "timetable");

            migrationBuilder.DropTable(
                name: "room_favorites",
                schema: "timetable");

            migrationBuilder.DropTable(
                name: "room_reports",
                schema: "timetable");

            migrationBuilder.DropTable(
                name: "rooms",
                schema: "timetable");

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
