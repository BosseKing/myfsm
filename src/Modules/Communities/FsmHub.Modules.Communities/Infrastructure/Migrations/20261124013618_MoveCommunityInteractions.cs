using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Communities.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveCommunityInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Commentaires, signalements et trace recopiés dans le moteur d'interactions (migré avant les modules), mêmes
            // identifiants. Publication : type « Post » ; commentaire : « Comment ». Retiré par la modération : supprimé,
            // avec qui et le motif. La trace de la communauté (historique) reste ici ; la transmission à l'administration
            // y est tracée (« Escalade ») : une trace est ajoutée si un signalement transmis n'en avait pas.
            migrationBuilder.Sql("""
                INSERT INTO interactions.comments (id, module, content_type, content_id, parent_id, author_id, body, status, report_count, created_at, edited_at,
                                                   deleted_by, removal_reason)
                SELECT c.id, 'Communities', 'Post', c.post_id, c.parent_id, c.author_id, c.body,
                       CASE c.status WHEN 'Retire' THEN 'Supprime' ELSE c.status END, c.report_count, c.created_at, NULL,
                       CASE c.status WHEN 'Retire' THEN 'Moderation' END,
                       CASE c.status WHEN 'Retire' THEN (SELECT left(l.note, 500) FROM communities.community_logs l
                           WHERE l.target_id = c.id AND l.action = 'Retrait' ORDER BY l.created_at DESC LIMIT 1) END
                FROM communities.post_comments c
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.reports (id, module, target_type, target_id, reporter_id, reason, comment, active, created_at)
                SELECT id, 'Communities', CASE target_type WHEN 'Commentaire' THEN 'Comment' ELSE 'Post' END,
                       target_id, reporter_id, reason, comment, active, created_at
                FROM communities.community_reports
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO communities.community_logs (id, community_id, target_id, actor_id, actor_name, action, note, created_at)
                SELECT gen_random_uuid(), r.community_id, r.target_id, NULL, 'Automatique', 'Escalade', 'Transmis avant le moteur d''interactions', max(r.escalated_at)
                FROM communities.community_reports r
                WHERE r.active AND r.escalated_at IS NOT NULL
                GROUP BY r.community_id, r.target_id
                HAVING NOT EXISTS (SELECT 1 FROM communities.community_logs l
                    WHERE l.target_id = r.target_id AND l.action = 'Escalade' AND l.created_at >= min(r.created_at));

                INSERT INTO interactions.moderation_log (id, module, target_type, target_id, target_user_id, actor_id, actor_name, action, reason, note, created_at)
                SELECT l.id, 'Communities', CASE WHEN c.id IS NOT NULL THEN 'Comment' ELSE 'Post' END, l.target_id,
                       COALESCE(c.author_id, p.author_id), l.actor_id, left(l.actor_name, 120),
                       CASE l.action WHEN 'Restauration' THEN 'Retablissement' ELSE l.action END, NULL, left(l.note, 1000), l.created_at
                FROM communities.community_logs l
                LEFT JOIN communities.post_comments c ON c.id = l.target_id
                LEFT JOIN communities.posts p ON p.id = l.target_id
                WHERE l.action IN ('MasquageAutomatique', 'Retrait', 'Restauration', 'Suppression', 'Escalade') AND (c.id IS NOT NULL OR p.id IS NOT NULL)
                ON CONFLICT (id) DO NOTHING;

                UPDATE communities.posts p SET comment_count = (
                    SELECT count(*) FROM communities.post_comments c WHERE c.post_id = p.id AND c.status = 'Visible');
                """);

            migrationBuilder.DropTable(
                name: "community_reports",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "post_comments",
                schema: "communities");

            migrationBuilder.DropColumn(
                name: "report_count",
                schema: "communities",
                table: "posts");

            migrationBuilder.CreateIndex(
                name: "ix_community_logs_target_id_action",
                schema: "communities",
                table: "community_logs",
                columns: new[] { "target_id", "action" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_community_logs_target_id_action",
                schema: "communities",
                table: "community_logs");

            migrationBuilder.AddColumn<int>(
                name: "report_count",
                schema: "communities",
                table: "posts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "community_reports",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    escalated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_community_reports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "post_comments",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_comments", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_community_reports_community_id_active",
                schema: "communities",
                table: "community_reports",
                columns: new[] { "community_id", "active" });

            migrationBuilder.CreateIndex(
                name: "ix_community_reports_target_type_target_id_reporter_id",
                schema: "communities",
                table: "community_reports",
                columns: new[] { "target_type", "target_id", "reporter_id" },
                unique: true,
                filter: "active");

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_author_id_created_at",
                schema: "communities",
                table: "post_comments",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_post_id_created_at",
                schema: "communities",
                table: "post_comments",
                columns: new[] { "post_id", "created_at" });
        }
    }
}
