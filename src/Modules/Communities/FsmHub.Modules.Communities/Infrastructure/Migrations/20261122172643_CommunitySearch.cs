using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace FsmHub.Modules.Communities.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CommunitySearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Recherche sans accents : unaccent() n'est pas IMMUTABLE (exigé par une colonne générée), d'où cette fonction.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION communities.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "search_vector",
                schema: "communities",
                table: "communities",
                type: "tsvector",
                nullable: true,
                computedColumnSql: "setweight(to_tsvector('french', communities.f_unaccent(coalesce(name, ''))), 'A') || setweight(to_tsvector('french', communities.f_unaccent(coalesce(description, ''))), 'B')",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_communities_name_key1",
                schema: "communities",
                table: "communities",
                column: "name_key")
                .Annotation("Npgsql:IndexMethod", "GIN")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_communities_search_vector",
                schema: "communities",
                table: "communities",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_communities_name_key1",
                schema: "communities",
                table: "communities");

            migrationBuilder.DropIndex(
                name: "ix_communities_search_vector",
                schema: "communities",
                table: "communities");

            migrationBuilder.DropColumn(
                name: "search_vector",
                schema: "communities",
                table: "communities");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS communities.f_unaccent(text);");
        }
    }
}
