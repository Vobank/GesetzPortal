using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GlossaryAliases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LegalTermAliases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LegalTermId = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsReviewed = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegalTermAliases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegalTermAliases_LegalTerms_LegalTermId",
                        column: x => x.LegalTermId,
                        principalTable: "LegalTerms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LegalTermNorms",
                columns: table => new
                {
                    LegalTermId = table.Column<int>(type: "integer", nullable: false),
                    NormId = table.Column<int>(type: "integer", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegalTermNorms", x => new { x.LegalTermId, x.NormId });
                    table.ForeignKey(
                        name: "FK_LegalTermNorms_LegalTerms_LegalTermId",
                        column: x => x.LegalTermId,
                        principalTable: "LegalTerms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LegalTermNorms_Norms_NormId",
                        column: x => x.NormId,
                        principalTable: "Norms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LegalTermAliases_LegalTermId",
                table: "LegalTermAliases",
                column: "LegalTermId");

            migrationBuilder.CreateIndex(
                name: "IX_LegalTermAliases_Text_LanguageCode",
                table: "LegalTermAliases",
                columns: new[] { "Text", "LanguageCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegalTermNorms_NormId",
                table: "LegalTermNorms",
                column: "NormId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LegalTermAliases");

            migrationBuilder.DropTable(
                name: "LegalTermNorms");
        }
    }
}
