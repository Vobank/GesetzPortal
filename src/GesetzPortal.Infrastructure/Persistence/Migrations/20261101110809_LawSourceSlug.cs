using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LawSourceSlug : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SourceSlug",
                table: "Laws",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // До этой миграции адрес на сайте и был папкой на gesetze-im-internet.de.
            // Короткие адреса ("aufenthg", "sgb-xii") импортёр выставит при следующем разборе закона.
            migrationBuilder.Sql("""UPDATE "Laws" SET "SourceSlug" = "Slug";""");

            migrationBuilder.CreateIndex(
                name: "IX_Laws_SourceSlug",
                table: "Laws",
                column: "SourceSlug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Laws_SourceSlug",
                table: "Laws");

            migrationBuilder.DropColumn(
                name: "SourceSlug",
                table: "Laws");
        }
    }
}
