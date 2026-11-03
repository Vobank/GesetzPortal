using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TitleTranslationLawSlug : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TitleTranslations_LanguageCode_SourceHash",
                table: "TitleTranslations");

            migrationBuilder.AddColumn<string>(
                name: "LawSlug",
                table: "TitleTranslations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_TitleTranslations_LanguageCode_SourceHash_LawSlug",
                table: "TitleTranslations",
                columns: new[] { "LanguageCode", "SourceHash", "LawSlug" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TitleTranslations_LanguageCode_SourceHash_LawSlug",
                table: "TitleTranslations");

            migrationBuilder.DropColumn(
                name: "LawSlug",
                table: "TitleTranslations");

            migrationBuilder.CreateIndex(
                name: "IX_TitleTranslations_LanguageCode_SourceHash",
                table: "TitleTranslations",
                columns: new[] { "LanguageCode", "SourceHash" },
                unique: true);
        }
    }
}
