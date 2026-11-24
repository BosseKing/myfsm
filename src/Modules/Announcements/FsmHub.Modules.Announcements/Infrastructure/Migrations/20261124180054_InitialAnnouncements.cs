using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace FsmHub.Modules.Announcements.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialAnnouncements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "announcements");

            // Recherche sans accents : unaccent() n'est pas IMMUTABLE (exigé par une colonne générée ou un index),
            // d'où cette fonction qui fixe le dictionnaire (pratique recommandée par PostgreSQL).
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION announcements.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.CreateTable(
                name: "announcement_revisions",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    announcement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    replaced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcement_revisions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "announcements",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_important = table.Column<bool>(type: "boolean", nullable: false),
                    pinned_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    comments_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    resource_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false, defaultValueSql: "'{}'::uuid[]"),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    comment_count = table.Column<int>(type: "integer", nullable: false),
                    last_comment_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    search_vector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "setweight(to_tsvector('french', announcements.f_unaccent(coalesce(title, ''))), 'A') || setweight(to_tsvector('french', announcements.f_unaccent(coalesce(body, ''))), 'B')", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "feed_visits",
                schema: "announcements",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_feed_visits", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "announcement_files",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    announcement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    storage_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    original_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    page_count = table.Column<int>(type: "integer", nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    blob_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcement_files", x => x.id);
                    table.ForeignKey(
                        name: "fk_announcement_files_announcements_announcement_id",
                        column: x => x.announcement_id,
                        principalSchema: "announcements",
                        principalTable: "announcements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "announcement_targets",
                schema: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    announcement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    program = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    level = table.Column<int>(type: "integer", nullable: true),
                    section = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    td = table.Column<int>(type: "integer", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcement_targets", x => x.id);
                    table.ForeignKey(
                        name: "fk_announcement_targets_announcements_announcement_id",
                        column: x => x.announcement_id,
                        principalSchema: "announcements",
                        principalTable: "announcements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_announcement_files_announcement_id",
                schema: "announcements",
                table: "announcement_files",
                column: "announcement_id");

            migrationBuilder.CreateIndex(
                name: "ix_announcement_files_uploaded_by_created_at",
                schema: "announcements",
                table: "announcement_files",
                columns: new[] { "uploaded_by", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_announcement_revisions_announcement_id",
                schema: "announcements",
                table: "announcement_revisions",
                column: "announcement_id");

            migrationBuilder.CreateIndex(
                name: "ix_announcement_targets_announcement_id",
                schema: "announcements",
                table: "announcement_targets",
                column: "announcement_id");

            migrationBuilder.CreateIndex(
                name: "ix_announcement_targets_group_id",
                schema: "announcements",
                table: "announcement_targets",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_announcement_targets_kind_program_level",
                schema: "announcements",
                table: "announcement_targets",
                columns: new[] { "kind", "program", "level" });

            migrationBuilder.CreateIndex(
                name: "ix_announcements_author_id_created_at",
                schema: "announcements",
                table: "announcements",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_announcements_search_vector",
                schema: "announcements",
                table: "announcements",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "ix_announcements_status_created_at",
                schema: "announcements",
                table: "announcements",
                columns: new[] { "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "announcement_files",
                schema: "announcements");

            migrationBuilder.DropTable(
                name: "announcement_revisions",
                schema: "announcements");

            migrationBuilder.DropTable(
                name: "announcement_targets",
                schema: "announcements");

            migrationBuilder.DropTable(
                name: "feed_visits",
                schema: "announcements");

            migrationBuilder.DropTable(
                name: "announcements",
                schema: "announcements");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS announcements.f_unaccent(text);");
        }
    }
}
