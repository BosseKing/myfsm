using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace FsmHub.Modules.Network.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PostSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Recherche sans accents : unaccent() n'est pas IMMUTABLE (exigé par une colonne générée), d'où cette fonction.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION network.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "search_vector",
                schema: "network",
                table: "posts",
                type: "tsvector",
                nullable: true,
                computedColumnSql: "to_tsvector('french', network.f_unaccent(coalesce(body, '')))",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_posts_search_vector",
                schema: "network",
                table: "posts",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_posts_search_vector",
                schema: "network",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "search_vector",
                schema: "network",
                table: "posts");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS network.f_unaccent(text);");
        }
    }
}
