using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LawAreaSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AreaSource",
                table: "Laws",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");

            // Отрасли, поставленные до сих пор, — из справочника LawCatalog (43 закона)
            migrationBuilder.Sql("""UPDATE "Laws" SET "AreaSource" = CASE WHEN "Area" = 'Unclassified' THEN 'None' ELSE 'Catalog' END;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AreaSource",
                table: "Laws");
        }
    }
}
