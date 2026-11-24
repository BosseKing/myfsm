using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Announcements.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveAnnouncementInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Commentaires, signalements et trace recopiés dans le moteur d'interactions (migré avant les modules), mêmes
            // identifiants. Annonce : type « Annonce » ; commentaire : « Comment ». Supprimé par l'auteur de l'annonce ou
            // retiré par la modération : un seul état « Supprimé », mais qui (et le motif) est conservé.
            migrationBuilder.Sql("""
                INSERT INTO interactions.comments (id, module, content_type, content_id, parent_id, author_id, body, status, report_count, created_at, edited_at,
                                                   deleted_by, removal_reason)
                SELECT c.id, 'Announcements', 'Annonce', c.announcement_id, c.parent_id, c.author_id, c.body,
                       CASE WHEN c.status IN ('Visible', 'Masque') THEN c.status ELSE 'Supprime' END, c.report_count, c.created_at, NULL,
                       CASE c.status WHEN 'Supprime' THEN 'Auteur' WHEN 'SupprimeParAuteurAnnonce' THEN 'AuteurContenu' WHEN 'Retire' THEN 'Moderation' END,
                       CASE c.status WHEN 'Retire' THEN (SELECT left(m.note, 500) FROM announcements.moderation_actions m
                           WHERE m.target_id = c.id AND m.action = 'Retrait' ORDER BY m.created_at DESC LIMIT 1) END
                FROM announcements.comments c
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.reports (id, module, target_type, target_id, reporter_id, reason, comment, active, created_at)
                SELECT id, 'Announcements', CASE target_type WHEN 'Commentaire' THEN 'Comment' ELSE 'Annonce' END,
                       target_id, reporter_id, reason, comment, active, created_at
                FROM announcements.content_reports
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.moderation_log (id, module, target_type, target_id, target_user_id, actor_id, actor_name, action, reason, note, created_at)
                SELECT m.id, 'Announcements', CASE m.target_type WHEN 'Commentaire' THEN 'Comment' ELSE 'Annonce' END, m.target_id,
                       COALESCE(c.author_id, a.author_id), m.moderator_id, left(m.moderator_name, 120),
                       CASE
                           WHEN m.action = 'Restauration' AND m.target_type = 'Annonce' THEN 'SignalementsRejetes'
                           WHEN m.action = 'Restauration' THEN 'Retablissement'
                           WHEN m.action = 'SuppressionParAuteur' THEN 'Suppression'
                           ELSE m.action END,
                       m.reason, left(m.note, 1000), m.created_at
                FROM announcements.moderation_actions m
                LEFT JOIN announcements.comments c ON c.id = m.target_id
                LEFT JOIN announcements.announcements a ON a.id = m.target_id
                ON CONFLICT (id) DO NOTHING;

                UPDATE announcements.announcements a SET comment_count = (
                    SELECT count(*) FROM announcements.comments c WHERE c.announcement_id = a.id AND c.status = 'Visible');
                """);

            migrationBuilder.DropTable(
                name: "comments",
                schema: "announcements");

            migrationBuilder.DropTable(
                name: "content_reports",
                schema: "announcements");

            migrationBuilder.DropTable(
                name: "moderation_actions",
                schema: "announcements");

            migrationBuilder.DropColumn(
                name: "report_count",
                schema: "announcements",
                table: "announcements");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "report_count",
                schema: "announcements",
                table: "announcements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "comments",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    announcement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_level = table.Column<int>(type: "integer", nullable: true),
                    author_program = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    author_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comments", x => x.id);
                    table.ForeignKey(
                        name: "fk_comments_announcements_announcement_id",
                        column: x => x.announcement_id,
                        principalSchema: "announcements",
                        principalTable: "announcements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "content_reports",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_content_reports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "moderation_actions",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    moderator_id = table.Column<Guid>(type: "uuid", nullable: true),
                    moderator_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_moderation_actions", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_comments_announcement_id_created_at",
                schema: "announcements",
                table: "comments",
                columns: new[] { "announcement_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_comments_author_id_created_at",
                schema: "announcements",
                table: "comments",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_comments_author_program_author_level_status",
                schema: "announcements",
                table: "comments",
                columns: new[] { "author_program", "author_level", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_content_reports_target_type_target_id_reporter_id",
                schema: "announcements",
                table: "content_reports",
                columns: new[] { "target_type", "target_id", "reporter_id" },
                unique: true,
                filter: "active");

            migrationBuilder.CreateIndex(
                name: "ix_moderation_actions_target_type_target_id",
                schema: "announcements",
                table: "moderation_actions",
                columns: new[] { "target_type", "target_id" });
        }
    }
}
