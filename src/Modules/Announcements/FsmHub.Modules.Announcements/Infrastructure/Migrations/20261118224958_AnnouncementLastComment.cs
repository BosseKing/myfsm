using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Announcements.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AnnouncementLastComment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_comment_at",
                schema: "announcements",
                table: "announcements",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_comment_at",
                schema: "announcements",
                table: "announcements");
        }
    }
}
