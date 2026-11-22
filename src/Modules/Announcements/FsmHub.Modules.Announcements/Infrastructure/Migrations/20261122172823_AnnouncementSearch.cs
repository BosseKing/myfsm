using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace FsmHub.Modules.Announcements.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AnnouncementSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Recherche sans accents : unaccent() n'est pas IMMUTABLE (exigé par une colonne générée), d'où cette fonction.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION announcements.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "search_vector",
                schema: "announcements",
                table: "announcements",
                type: "tsvector",
                nullable: true,
                computedColumnSql: "setweight(to_tsvector('french', announcements.f_unaccent(coalesce(title, ''))), 'A') || setweight(to_tsvector('french', announcements.f_unaccent(coalesce(body, ''))), 'B')",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_announcements_search_vector",
                schema: "announcements",
                table: "announcements",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_announcements_search_vector",
                schema: "announcements",
                table: "announcements");

            migrationBuilder.DropColumn(
                name: "search_vector",
                schema: "announcements",
                table: "announcements");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS announcements.f_unaccent(text);");
        }
    }
}
