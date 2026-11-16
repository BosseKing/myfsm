using System;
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
                    edupage_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    full_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    program = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    level = table.Column<short>(type: "smallint", nullable: true),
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

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_edupage_id",
                schema: "groups",
                table: "student_groups",
                column: "edupage_id",
                unique: true);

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "student_groups",
                schema: "groups");
        }
    }
}
