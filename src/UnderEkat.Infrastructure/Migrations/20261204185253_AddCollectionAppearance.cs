using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderEkat.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCollectionAppearance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "collections",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "icon",
                table: "collections",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "📍");

            migrationBuilder.AddColumn<string>(
                name: "tint",
                table: "collections",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "description",
                table: "collections");

            migrationBuilder.DropColumn(
                name: "icon",
                table: "collections");

            migrationBuilder.DropColumn(
                name: "tint",
                table: "collections");
        }
    }
}
