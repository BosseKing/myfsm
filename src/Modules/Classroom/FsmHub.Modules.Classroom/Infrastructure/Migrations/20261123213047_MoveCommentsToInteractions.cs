using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Classroom.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveCommentsToInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Recopie dans le moteur d'interactions (schéma « interactions », migré avant les modules), identifiants conservés.
            // Les signalements du Classroom n'avaient pas d'identifiant : un nouveau est créé ; actifs tant que le commentaire existe.
            migrationBuilder.Sql("""
                INSERT INTO interactions.comments (id, module, content_type, content_id, parent_id, author_id, body, status, report_count, created_at, edited_at)
                SELECT id, 'Classroom', 'Post', post_id, parent_id, author_id, body, status, report_count, created_at, NULL
                FROM classroom.post_comments
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.reports (id, module, target_type, target_id, reporter_id, reason, comment, active, created_at)
                SELECT gen_random_uuid(), 'Classroom', 'Comment', r.comment_id, r.reporter_id, r.reason, NULL, c.status <> 'Supprime', r.created_at
                FROM classroom.comment_reports r JOIN classroom.post_comments c ON c.id = r.comment_id;
                """);

            migrationBuilder.DropTable(
                name: "comment_reports",
                schema: "classroom");

            migrationBuilder.DropTable(
                name: "post_comments",
                schema: "classroom");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "comment_reports",
                schema: "classroom",
                columns: table => new
                {
                    comment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comment_reports", x => new { x.comment_id, x.reporter_id });
                });

            migrationBuilder.CreateTable(
                name: "post_comments",
                schema: "classroom",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_comments", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_post_id_created_at",
                schema: "classroom",
                table: "post_comments",
                columns: new[] { "post_id", "created_at" });
        }
    }
}
