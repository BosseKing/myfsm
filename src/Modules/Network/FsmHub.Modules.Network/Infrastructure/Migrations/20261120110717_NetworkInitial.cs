using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Network.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NetworkInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "network");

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
                name: "moderation_log",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    target_type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    target_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    note = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_moderation_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "post_comments",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_comments", x => x.id);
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
                    like_count = table.Column<int>(type: "integer", nullable: false),
                    comment_count = table.Column<int>(type: "integer", nullable: false),
                    report_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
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
                    banner_version = table.Column<long>(type: "bigint", nullable: true),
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
                name: "reports",
                schema: "network",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reports", x => x.id);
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
                name: "ix_moderation_log_created_at",
                schema: "network",
                table: "moderation_log",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_moderation_log_target_user_id_created_at",
                schema: "network",
                table: "moderation_log",
                columns: new[] { "target_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_author_id_created_at",
                schema: "network",
                table: "post_comments",
                columns: new[] { "author_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_post_comments_post_id_created_at",
                schema: "network",
                table: "post_comments",
                columns: new[] { "post_id", "created_at" });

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

            migrationBuilder.CreateIndex(
                name: "ix_reports_active_created_at",
                schema: "network",
                table: "reports",
                columns: new[] { "active", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_target_type_target_id_reporter_id",
                schema: "network",
                table: "reports",
                columns: new[] { "target_type", "target_id", "reporter_id" },
                unique: true,
                filter: "active");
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
                name: "moderation_log",
                schema: "network");

            migrationBuilder.DropTable(
                name: "post_comments",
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
                name: "reports",
                schema: "network");

            migrationBuilder.DropTable(
                name: "posts",
                schema: "network");
        }
    }
}
