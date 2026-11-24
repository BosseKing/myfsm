using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Resources.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveResourceReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Signalements et trace recopiés dans le moteur d'interactions (migré avant les modules), mêmes identifiants.
            // Ressource : type « Ressource ». Restauration d'une ressource masquée : « Retablissement », sinon
            // « SignalementsRejetes » (signalements classés, ressource restée en ligne).
            migrationBuilder.Sql("""
                INSERT INTO interactions.reports (id, module, target_type, target_id, reporter_id, reason, comment, active, created_at)
                SELECT id, 'Resources', 'Ressource', resource_id, reporter_id, reason, comment, active, created_at
                FROM resources.resource_reports
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO interactions.moderation_log (id, module, target_type, target_id, target_user_id, actor_id, actor_name, action, reason, note, created_at)
                SELECT m.id, 'Resources', 'Ressource', m.resource_id, r.uploader_id, m.moderator_id, left(m.moderator_name, 120),
                       CASE WHEN m.action = 'Restauration' AND EXISTS (SELECT 1 FROM resources.moderation_actions h
                                WHERE h.resource_id = m.resource_id AND h.action = 'MasquageAutomatique' AND h.created_at < m.created_at)
                            THEN 'Retablissement'
                            WHEN m.action = 'Restauration' THEN 'SignalementsRejetes'
                            ELSE m.action END,
                       m.reason, left(m.note, 1000), m.created_at
                FROM resources.moderation_actions m
                LEFT JOIN resources.resources r ON r.id = m.resource_id
                ON CONFLICT (id) DO NOTHING;
                """);

            migrationBuilder.DropTable(
                name: "moderation_actions",
                schema: "resources");

            migrationBuilder.DropTable(
                name: "resource_reports",
                schema: "resources");

            migrationBuilder.DropColumn(
                name: "report_count",
                schema: "resources",
                table: "resources");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "report_count",
                schema: "resources",
                table: "resources",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "moderation_actions",
                schema: "resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    moderator_id = table.Column<Guid>(type: "uuid", nullable: true),
                    moderator_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_moderation_actions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "resource_reports",
                schema: "resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resource_reports", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_moderation_actions_resource_id",
                schema: "resources",
                table: "moderation_actions",
                column: "resource_id");

            migrationBuilder.CreateIndex(
                name: "ix_resource_reports_resource_id_reporter_id",
                schema: "resources",
                table: "resource_reports",
                columns: new[] { "resource_id", "reporter_id" },
                unique: true,
                filter: "active");
        }
    }
}
