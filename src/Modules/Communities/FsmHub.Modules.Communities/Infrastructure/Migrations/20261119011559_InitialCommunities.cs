using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Communities.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCommunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "communities");

            migrationBuilder.CreateTable(
                name: "club_followers",
                schema: "communities",
                columns: table => new
                {
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_followers", x => new { x.community_id, x.user_id });
                });

            migrationBuilder.CreateTable(
                name: "communities",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    image_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    contact = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    visibility = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    status_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    video_quota_bytes = table.Column<long>(type: "bigint", nullable: false),
                    video_used_bytes = table.Column<long>(type: "bigint", nullable: false),
                    follower_count = table.Column<int>(type: "integer", nullable: false),
                    member_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    files_purged = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_communities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "community_logs",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    note = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_community_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "community_people",
                schema: "communities",
                columns: table => new
                {
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    membership = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    position = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    invited_by = table.Column<Guid>(type: "uuid", nullable: true),
                    invited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejoin_blocked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invites_ignored = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_community_people", x => new { x.community_id, x.user_id });
                });

            migrationBuilder.CreateTable(
                name: "community_reports",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    escalated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_community_reports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "event_interests",
                schema: "communities",
                columns: table => new
                {
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_interests", x => new { x.post_id, x.user_id });
                });

            migrationBuilder.CreateTable(
                name: "post_comments",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_comments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "posts",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    author_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                    video_provider = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    video_ref = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    event_starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    event_place = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    status = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                    interested_count = table.Column<int>(type: "integer", nullable: false),
                    comment_count = table.Column<int>(type: "integer", nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "post_media",
                schema: "communities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: true),
                    community_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    raw_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    thumbnail_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    content_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    raw_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    width = table.Column<int>(type: "integer", nullable: true),
                    height = table.Column<int>(type: "integer", nullable: true),
                    duration_seconds = table.Column<int>(type: "integer", nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    video_state = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    attached = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processing_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    blob_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_media", x => x.id);
                    table.ForeignKey(
                        name: "fk_post_media_posts_post_id",
                        column: x => x.post_id,
                        principalSchema: "communities",
                        principalTable: "posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_club_followers_user_id",
                schema: "communities",
                table: "club_followers",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_communities_created_by",
                schema: "communities",
                table: "communities",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "ix_communities_kind_slug",
                schema: "communities",
                table: "communities",
                columns: new[] { "kind", "slug" });

            migrationBuilder.CreateIndex(
                name: "ix_communities_kind_status",
                schema: "communities",
                table: "communities",
                columns: new[] { "kind", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_communities_name_key",
                schema: "communities",
                table: "communities",
                column: "name_key",
                unique: true,
                filter: "kind = 'Club' AND status IN ('EnAttente', 'Actif', 'Suspendu')");

            migrationBuilder.CreateIndex(
                name: "ix_community_logs_community_id_created_at",
                schema: "communities",
                table: "community_logs",
                columns: new[] { "community_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_community_people_invited_by_invited_at",
                schema: "communities",
                table: "community_people",
                columns: new[] { "invited_by", "invited_at" });

            migrationBuilder.CreateIndex(
                name: "ix_community_people_user_id_membership",
                schema: "communities",
                table: "community_people",
                columns: new[] { "user_id", "membership" });

            migrationBuilder.CreateIndex(
                name: "ix_community_reports_community_id_active",
                schema: "communities",
                table: "community_reports",
                columns: new[] { "community_id", "active" });

            migrationBuilder.CreateIndex(
                name: "ix_community_reports_target_type_target_id_reporter_id",
                schema: "communities",
                table: "community_reports",
                columns: new[] { "target_type", "target_id", "reporter_id" },
                unique: true,
                filter: "active");

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_author_id_created_at",
                schema: "communities",
                table: "post_comments",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_post_id_created_at",
                schema: "communities",
                table: "post_comments",
                columns: new[] { "post_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_media_community_id_kind",
                schema: "communities",
                table: "post_media",
                columns: new[] { "community_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "ix_post_media_kind_video_state_created_at",
                schema: "communities",
                table: "post_media",
                columns: new[] { "kind", "video_state", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_media_post_id",
                schema: "communities",
                table: "post_media",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "ix_posts_author_id_created_at",
                schema: "communities",
                table: "posts",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_posts_community_id_status_created_at",
                schema: "communities",
                table: "posts",
                columns: new[] { "community_id", "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "club_followers",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "communities",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "community_logs",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "community_people",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "community_reports",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "event_interests",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "post_comments",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "post_media",
                schema: "communities");

            migrationBuilder.DropTable(
                name: "posts",
                schema: "communities");
        }
    }
}
