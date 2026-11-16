using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Groups.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SameYearReassignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "groups_without_replacement",
                schema: "groups",
                table: "sync_runs",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]"); // lignes existantes : tableau vide

            migrationBuilder.AddColumn<List<string>>(
                name: "reassigned_groups",
                schema: "groups",
                table: "sync_runs",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]"); // lignes existantes : tableau vide

            migrationBuilder.AddColumn<int>(
                name: "students_reassigned",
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
                name: "groups_without_replacement",
                schema: "groups",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "reassigned_groups",
                schema: "groups",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "students_reassigned",
                schema: "groups",
                table: "sync_runs");
        }
    }
}
