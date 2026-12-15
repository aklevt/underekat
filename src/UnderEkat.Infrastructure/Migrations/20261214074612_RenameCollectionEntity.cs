using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderEkat.Api.Infrastructure.Migrations
{
    /// <summary>
    /// Обновляет snapshot модели после переименования сущности Collection в PlaceCollection
    /// Таблицы collections и collection_places не меняются
    /// </summary>
    public partial class RenameCollectionEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
