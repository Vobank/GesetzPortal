using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LawNameSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:vector", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");

            // Поиск по названию (Q17): то же выражение, что в LawReader.TitleMatchesAsync. Индекс по выражению
            // EF описать не умеет — только здесь, в модели его нет
            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_Laws_NameTrgm" ON "Laws" USING gin (
                    lower(coalesce("OfficialAbbreviation", '') || ' ' || "Abbreviation" || ' ' || coalesce("ShortTitle", '') || ' ' || "Title")
                    gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Laws_NameTrgm\"");
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:vector", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
        }
    }
}
