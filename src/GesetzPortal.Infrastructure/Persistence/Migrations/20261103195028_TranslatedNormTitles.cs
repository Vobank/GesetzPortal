using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;
using Pgvector;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TranslatedNormTitles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TranslatedNormTitles",
                columns: table => new
                {
                    NormId = table.Column<int>(type: "integer", nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    SourceHash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    Model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Embedding = table.Column<Vector>(type: "vector(1024)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SearchVector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "to_tsvector(CASE WHEN \"LanguageCode\" = 'ru' THEN 'russian'::regconfig ELSE 'simple'::regconfig END, coalesce(\"Text\", ''))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TranslatedNormTitles", x => new { x.NormId, x.LanguageCode });
                    table.ForeignKey(
                        name: "FK_TranslatedNormTitles_Norms_NormId",
                        column: x => x.NormId,
                        principalTable: "Norms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TranslatedNormTitles_Embedding",
                table: "TranslatedNormTitles",
                column: "Embedding")
                .Annotation("Npgsql:IndexMethod", "hnsw")
                .Annotation("Npgsql:IndexOperators", new[] { "vector_cosine_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_TranslatedNormTitles_SearchVector",
                table: "TranslatedNormTitles",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "GIN");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TranslatedNormTitles");
        }
    }
}
