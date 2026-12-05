using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderEkat.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFavoritesAndProductEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "favorite_places",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    place_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_favorite_places", x => new { x.user_id, x.place_id });
                    table.ForeignKey(
                        name: "FK_favorite_places_places_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_favorite_places_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "product_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    visitor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_events", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_favorite_places_place_id",
                table: "favorite_places",
                column: "place_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_events_occurred_at",
                table: "product_events",
                column: "occurred_at");

            migrationBuilder.CreateIndex(
                name: "IX_product_events_visitor_id_occurred_at",
                table: "product_events",
                columns: new[] { "visitor_id", "occurred_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "favorite_places");

            migrationBuilder.DropTable(
                name: "product_events");
        }
    }
}
