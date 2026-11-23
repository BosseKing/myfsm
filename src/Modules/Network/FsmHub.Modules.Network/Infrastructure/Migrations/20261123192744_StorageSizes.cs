using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FsmHub.Modules.Network.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StorageSizes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "avatar_bytes",
                schema: "network",
                table: "profiles",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "banner_bytes",
                schema: "network",
                table: "profiles",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "size_bytes",
                schema: "network",
                table: "post_images",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "avatar_bytes",
                schema: "network",
                table: "profiles");

            migrationBuilder.DropColumn(
                name: "banner_bytes",
                schema: "network",
                table: "profiles");

            migrationBuilder.DropColumn(
                name: "size_bytes",
                schema: "network",
                table: "post_images");
        }
    }
}
