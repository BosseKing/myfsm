using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Traffic.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialTraffic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "traffic");

            migrationBuilder.CreateTable(
                name: "ip_bans",
                schema: "traffic",
                columns: table => new
                {
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ip_bans", x => x.ip);
                });

            migrationBuilder.CreateTable(
                name: "requests",
                schema: "traffic",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    country = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    user_agent = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    client_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    bot_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_requests", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_requests_at",
                schema: "traffic",
                table: "requests",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "ix_requests_decision_at",
                schema: "traffic",
                table: "requests",
                columns: new[] { "decision", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_ip_at",
                schema: "traffic",
                table: "requests",
                columns: new[] { "ip", "at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ip_bans",
                schema: "traffic");

            migrationBuilder.DropTable(
                name: "requests",
                schema: "traffic");
        }
    }
}
