using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Interactions.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "interactions");

            migrationBuilder.CreateTable(
                name: "comments",
                schema: "interactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    module = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    content_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    content_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    removal_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "moderation_log",
                schema: "interactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    module = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    target_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_moderation_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reports",
                schema: "interactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    module = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    target_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reports", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_comments_author_id_module_created_at",
                schema: "interactions",
                table: "comments",
                columns: new[] { "author_id", "module", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_comments_module_content_type_content_id_created_at",
                schema: "interactions",
                table: "comments",
                columns: new[] { "module", "content_type", "content_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_comments_module_status_report_count",
                schema: "interactions",
                table: "comments",
                columns: new[] { "module", "status", "report_count" });

            migrationBuilder.CreateIndex(
                name: "ix_moderation_log_module_created_at",
                schema: "interactions",
                table: "moderation_log",
                columns: new[] { "module", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_moderation_log_module_target_type_target_id_created_at",
                schema: "interactions",
                table: "moderation_log",
                columns: new[] { "module", "target_type", "target_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_module_target_type_target_id_active",
                schema: "interactions",
                table: "reports",
                columns: new[] { "module", "target_type", "target_id", "active" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_module_target_type_target_id_reporter_id",
                schema: "interactions",
                table: "reports",
                columns: new[] { "module", "target_type", "target_id", "reporter_id" },
                unique: true,
                filter: "active");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comments",
                schema: "interactions");

            migrationBuilder.DropTable(
                name: "moderation_log",
                schema: "interactions");

            migrationBuilder.DropTable(
                name: "reports",
                schema: "interactions");
        }
    }
}
