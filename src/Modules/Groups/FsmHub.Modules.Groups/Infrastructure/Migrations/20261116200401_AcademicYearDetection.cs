using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Groups.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AcademicYearDetection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "academic_year_changed",
                schema: "groups",
                table: "sync_runs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "previous_edupage_year",
                schema: "groups",
                table: "sync_runs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "students_flagged_for_reselection",
                schema: "groups",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "academic_year_changed",
                schema: "groups",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "previous_edupage_year",
                schema: "groups",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "students_flagged_for_reselection",
                schema: "groups",
                table: "sync_runs");
        }
    }
}
