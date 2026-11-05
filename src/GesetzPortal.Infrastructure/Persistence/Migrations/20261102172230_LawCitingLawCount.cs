using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LawCitingLawCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CitingLawCount",
                table: "Laws",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Вес законов по уже загруженным ссылкам (S11); дальше пересчитывает импорт
            // «;» в конце — иначе скрипт миграций для сервера (migrations script --idempotent) не выполняется (D48)
            migrationBuilder.Sql(GesetzPortal.Infrastructure.Search.LawImportance.RecalculateSql + ";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CitingLawCount",
                table: "Laws");
        }
    }
}
