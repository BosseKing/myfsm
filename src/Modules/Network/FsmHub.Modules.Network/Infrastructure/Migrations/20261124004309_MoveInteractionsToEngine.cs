using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Network.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveInteractionsToEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Commentaires, signalements et trace recopiés dans le moteur d'interactions (migré avant les modules), mêmes
            // identifiants. Commentaire retiré par l'administration : supprimé (le moteur n'a qu'un état). Publication :
            // type « Publication » ; commentaire : « Comment » ; suspension : « Compte » (identifiant du compte).
            migrationBuilder.Sql("""
                INSERT INTO interactions.comments (id, module, content_type, content_id, parent_id, author_id, body, status, report_count, created_at, edited_at,
                                                   deleted_by, removal_reason)
                SELECT c.id, 'Network', 'Publication', c.post_id, c.parent_id, c.author_id, c.body,
                       CASE c.status WHEN 'Retire' THEN 'Supprime' ELSE c.status END, c.report_count, c.created_at, NULL,
                       CASE c.status WHEN 'Retire' THEN 'Moderation' END,
                       CASE c.status WHEN 'Retire' THEN (SELECT left(l.note, 500) FROM network.moderation_log l
                           WHERE l.target_id = c.id AND l.action = 'Retrait' ORDER BY l.created_at DESC LIMIT 1) END
                FROM network.post_comments c
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.reports (id, module, target_type, target_id, reporter_id, reason, comment, active, created_at)
                SELECT id, 'Network', CASE target_type WHEN 'Commentaire' THEN 'Comment' ELSE target_type END,
                       target_id, reporter_id, reason, comment, active, created_at
                FROM network.reports
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.moderation_log (id, module, target_type, target_id, target_user_id, actor_id, actor_name, action, reason, note, created_at)
                SELECT id, 'Network', CASE COALESCE(target_type, 'Compte') WHEN 'Commentaire' THEN 'Comment' ELSE COALESCE(target_type, 'Compte') END,
                       COALESCE(target_id, target_user_id), target_user_id, actor_id, left(actor_name, 120),
                       CASE action WHEN 'Restauration' THEN 'Retablissement' WHEN 'SignalementsIgnores' THEN 'SignalementsRejetes' ELSE action END,
                       NULL, left(note, 1000), created_at
                FROM network.moderation_log
                ON CONFLICT (id) DO NOTHING;

                UPDATE network.posts p SET comment_count = (
                    SELECT count(*) FROM network.post_comments c WHERE c.post_id = p.id AND c.status = 'Visible');
                """);

            migrationBuilder.DropTable(
                name: "moderation_log",
                schema: "network");

            migrationBuilder.DropTable(
                name: "post_comments",
                schema: "network");

            migrationBuilder.DropTable(
                name: "reports",
                schema: "network");

            migrationBuilder.DropColumn(
                name: "report_count",
                schema: "network",
                table: "posts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "report_count",
                schema: "network",
                table: "posts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "moderation_log",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    target_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_moderation_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "post_comments",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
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

            migrationBuilder.CreateTable(
                name: "reports",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reports", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_moderation_log_created_at",
                schema: "network",
                table: "moderation_log",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_moderation_log_target_user_id_created_at",
                schema: "network",
                table: "moderation_log",
                columns: new[] { "target_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_author_id_created_at",
                schema: "network",
                table: "post_comments",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_post_id_created_at",
                schema: "network",
                table: "post_comments",
                columns: new[] { "post_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_active_created_at",
                schema: "network",
                table: "reports",
                columns: new[] { "active", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_target_type_target_id_reporter_id",
                schema: "network",
                table: "reports",
                columns: new[] { "target_type", "target_id", "reporter_id" },
                unique: true,
                filter: "active");
        }
    }
}
