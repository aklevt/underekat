using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderEkat.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicationAndFeaturedCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_published",
                table: "places",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_featured",
                table: "collections",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE collections SET is_featured = TRUE
                WHERE owner_id = 'bb000000-0000-4000-8000-000000000001' AND is_public AND NOT is_deleted
                """);

            migrationBuilder.Sql("""
                UPDATE places AS p SET is_published = TRUE
                WHERE NOT p.is_deleted AND EXISTS (
                    SELECT 1 FROM collection_places AS link
                    JOIN collections AS c ON c.id = link.collection_id
                    WHERE link.place_id = p.id AND c.owner_id = p.author_id AND c.is_public AND NOT c.is_deleted
                )
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_published",
                table: "places");

            migrationBuilder.DropColumn(
                name: "is_featured",
                table: "collections");
        }
    }
}
