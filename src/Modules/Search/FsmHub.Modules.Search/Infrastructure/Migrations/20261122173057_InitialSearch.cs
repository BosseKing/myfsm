using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Search.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "search");

            migrationBuilder.CreateTable(
                name: "people_limit_hits",
                schema: "search",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hour_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_people_limit_hits", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_people_limit_hits_hour_start",
                schema: "search",
                table: "people_limit_hits",
                column: "hour_start");

            migrationBuilder.CreateIndex(
                name: "ix_people_limit_hits_user_id_hour_start",
                schema: "search",
                table: "people_limit_hits",
                columns: new[] { "user_id", "hour_start" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "people_limit_hits",
                schema: "search");
        }
    }
}
