using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Interactions.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CommentRemovalInfo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "deleted_by",
                schema: "interactions",
                table: "comments",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "removal_reason",
                schema: "interactions",
                table: "comments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            // Commentaires déjà recopiés et retirés par la modération (trace « Retrait ») : qui et pourquoi retrouvés.
            migrationBuilder.Sql("""
                UPDATE interactions.comments c SET deleted_by = 'Moderation', removal_reason = left(l.note, 500)
                FROM (SELECT DISTINCT ON (target_id) target_id, note FROM interactions.moderation_log
                      WHERE target_type = 'Comment' AND action = 'Retrait' ORDER BY target_id, created_at DESC) l
                WHERE c.id = l.target_id AND c.status = 'Supprime';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "deleted_by",
                schema: "interactions",
                table: "comments");

            migrationBuilder.DropColumn(
                name: "removal_reason",
                schema: "interactions",
                table: "comments");
        }
    }
}
