using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace FsmHub.Modules.Network.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialNetwork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "network");

            // Recherche sans accents : unaccent() n'est pas IMMUTABLE (exigé par une colonne générée ou un index),
            // d'où cette fonction qui fixe le dictionnaire (pratique recommandée par PostgreSQL).
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION network.f_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.CreateTable(
                name: "blocks",
                schema: "network",
                columns: table => new
                {
                    blocker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    blocked_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_blocks", x => new { x.blocker_id, x.blocked_id });
                });

            migrationBuilder.CreateTable(
                name: "connection_requests",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sender_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pair_low = table.Column<Guid>(type: "uuid", nullable: false),
                    pair_high = table.Column<Guid>(type: "uuid", nullable: false),
                    message = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_connection_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "connections",
                schema: "network",
                columns: table => new
                {
                    user_a = table.Column<Guid>(type: "uuid", nullable: false),
                    user_b = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_connections", x => new { x.user_a, x.user_b });
                    table.CheckConstraint("ck_connections_ordered", "user_a < user_b");
                });

            migrationBuilder.CreateTable(
                name: "post_likes",
                schema: "network",
                columns: table => new
                {
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_likes", x => new { x.post_id, x.user_id });
                });

            migrationBuilder.CreateTable(
                name: "posts",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    visibility = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    video_source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    video_ref = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    comments_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    resource_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false, defaultValueSql: "'{}'::uuid[]"),
                    like_count = table.Column<int>(type: "integer", nullable: false),
                    comment_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    search_vector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "to_tsvector('french', network.f_unaccent(coalesce(body, '')))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "profiles",
                schema: "network",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handle = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    bio = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    linked_in = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    git_hub = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    website = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    avatar_version = table.Column<long>(type: "bigint", nullable: true),
                    avatar_bytes = table.Column<long>(type: "bigint", nullable: true),
                    banner_version = table.Column<long>(type: "bigint", nullable: true),
                    banner_bytes = table.Column<long>(type: "bigint", nullable: true),
                    request_policy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    connections_visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    posting_suspended_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    posting_suspension_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profiles", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "post_images",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: true),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_images", x => x.id);
                    table.ForeignKey(
                        name: "fk_post_images_posts_post_id",
                        column: x => x.post_id,
                        principalSchema: "network",
                        principalTable: "posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_blocks_blocked_id",
                schema: "network",
                table: "blocks",
                column: "blocked_id");

            migrationBuilder.CreateIndex(
                name: "ix_connection_requests_pair_low_pair_high",
                schema: "network",
                table: "connection_requests",
                columns: new[] { "pair_low", "pair_high" },
                unique: true,
                filter: "status IN ('EnAttente', 'Ignoree')");

            migrationBuilder.CreateIndex(
                name: "ix_connection_requests_recipient_id_status",
                schema: "network",
                table: "connection_requests",
                columns: new[] { "recipient_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_connection_requests_sender_id_status_created_at",
                schema: "network",
                table: "connection_requests",
                columns: new[] { "sender_id", "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_connections_user_b",
                schema: "network",
                table: "connections",
                column: "user_b");

            migrationBuilder.CreateIndex(
                name: "ix_post_images_post_id",
                schema: "network",
                table: "post_images",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "ix_post_images_uploaded_by_created_at",
                schema: "network",
                table: "post_images",
                columns: new[] { "uploaded_by", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_likes_post_id_created_at",
                schema: "network",
                table: "post_likes",
                columns: new[] { "post_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_posts_author_id_created_at",
                schema: "network",
                table: "posts",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_posts_search_vector",
                schema: "network",
                table: "posts",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "ix_posts_status_visibility_created_at",
                schema: "network",
                table: "posts",
                columns: new[] { "status", "visibility", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_profiles_handle",
                schema: "network",
                table: "profiles",
                column: "handle",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blocks",
                schema: "network");

            migrationBuilder.DropTable(
                name: "connection_requests",
                schema: "network");

            migrationBuilder.DropTable(
                name: "connections",
                schema: "network");

            migrationBuilder.DropTable(
                name: "post_images",
                schema: "network");

            migrationBuilder.DropTable(
                name: "post_likes",
                schema: "network");

            migrationBuilder.DropTable(
                name: "profiles",
                schema: "network");

            migrationBuilder.DropTable(
                name: "posts",
                schema: "network");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS network.f_unaccent(text);");
        }
    }
}
