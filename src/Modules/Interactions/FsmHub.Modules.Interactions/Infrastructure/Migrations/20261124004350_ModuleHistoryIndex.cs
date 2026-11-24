using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Interactions.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ModuleHistoryIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_moderation_log_module_created_at",
                schema: "interactions",
                table: "moderation_log",
                columns: new[] { "module", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_moderation_log_module_created_at",
                schema: "interactions",
                table: "moderation_log");
        }
    }
}
