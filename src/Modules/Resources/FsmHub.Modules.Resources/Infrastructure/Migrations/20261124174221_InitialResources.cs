using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace FsmHub.Modules.Resources.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialResources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "resources");

            // Recherche sans accents : unaccent() n'est pas IMMUTABLE (exigé par une colonne générée ou un index),
            // d'où cette fonction qui fixe le dictionnaire (pratique recommandée par PostgreSQL).
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION resources.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.CreateTable(
                name: "resource_downloads",
                schema: "resources",
                columns: table => new
                {
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resource_downloads", x => new { x.resource_id, x.user_id });
                });

            migrationBuilder.CreateTable(
                name: "stored_files",
                schema: "resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    storage_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    original_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    page_count = table.Column<int>(type: "integer", nullable: true),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attached = table.Column<bool>(type: "boolean", nullable: false),
                    blocked = table.Column<bool>(type: "boolean", nullable: false),
                    blob_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stored_files", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "resources",
                schema: "resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    program = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    subject_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    subject_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    exam_year = table.Column<int>(type: "integer", nullable: true),
                    exam_session = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploader_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploader_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    uploader_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    uploaded_as_teacher = table.Column<bool>(type: "boolean", nullable: false),
                    anonymous = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    download_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    search_vector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "setweight(to_tsvector('french', resources.f_unaccent(coalesce(title, ''))), 'A') || setweight(to_tsvector('french', resources.f_unaccent(coalesce(subject_name, ''))), 'B') || setweight(to_tsvector('french', resources.f_unaccent(coalesce(description, ''))), 'C')", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resources", x => x.id);
                    table.ForeignKey(
                        name: "fk_resources_files_file_id",
                        column: x => x.file_id,
                        principalSchema: "resources",
                        principalTable: "stored_files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_resources_file_id",
                schema: "resources",
                table: "resources",
                column: "file_id");

            migrationBuilder.CreateIndex(
                name: "ix_resources_program_level_subject_key_status",
                schema: "resources",
                table: "resources",
                columns: new[] { "program", "level", "subject_key", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_resources_search_vector",
                schema: "resources",
                table: "resources",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "ix_resources_uploader_id_created_at",
                schema: "resources",
                table: "resources",
                columns: new[] { "uploader_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_sha256",
                schema: "resources",
                table: "stored_files",
                column: "sha256",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_uploaded_by_created_at",
                schema: "resources",
                table: "stored_files",
                columns: new[] { "uploaded_by", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "resource_downloads",
                schema: "resources");

            migrationBuilder.DropTable(
                name: "resources",
                schema: "resources");

            migrationBuilder.DropTable(
                name: "stored_files",
                schema: "resources");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS resources.f_unaccent(text);");
        }
    }
}
