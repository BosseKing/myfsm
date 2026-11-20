using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Timetable.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RoomsAndClosures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "room_occupancy_snapshots",
                schema: "timetable");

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

            migrationBuilder.CreateTable(
                name: "room_occupancy_snapshots",
                schema: "timetable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edupage_year = table.Column<int>(type: "integer", nullable: true),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    timetable_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_occupancy_snapshots", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_room_occupancy_snapshots_fetched_at",
                schema: "timetable",
                table: "room_occupancy_snapshots",
                column: "fetched_at");
        }
    }
}
