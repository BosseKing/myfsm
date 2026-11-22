using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Identity.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Recherche de personnes : nom complet sans accents ni casse, index GIN trigrammes (pg_trgm) pour les
    /// correspondances partielles et les fautes de frappe. unaccent() n'étant pas immuable, une fonction
    /// immuable propre au schéma l'enveloppe (comme resources.f_unaccent).
    /// </summary>
    public partial class PeopleSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION identity.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);
            migrationBuilder.Sql("""
                CREATE INDEX ix_users_name_search ON identity.users
                USING gin (identity.f_unaccent(lower(first_name || ' ' || last_name)) gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS identity.ix_users_name_search;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS identity.f_unaccent(text);");
        }
    }
}
