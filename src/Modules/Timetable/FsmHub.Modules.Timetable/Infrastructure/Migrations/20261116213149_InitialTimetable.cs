using System;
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
                name: "room_occupancy_snapshots",
                schema: "timetable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edupage_year = table.Column<int>(type: "integer", nullable: true),
                    timetable_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false)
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "room_occupancy_snapshots",
                schema: "timetable");
        }
    }
}
