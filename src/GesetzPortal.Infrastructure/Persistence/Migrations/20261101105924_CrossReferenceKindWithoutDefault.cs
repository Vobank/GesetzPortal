using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CrossReferenceKindWithoutDefault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "TargetKind",
                table: "CrossReferences",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldDefaultValueSql: "'Section'");

            // Ссылки, записанные до появления столбца (шаг 3), получили 'Section' и для "Artikel N".
            // В ядре такая одна — в закрытой редакции sgb_12 «Inhaltsverzeichnis».
            migrationBuilder.Sql(
                """UPDATE "CrossReferences" SET "TargetKind" = 'Article' WHERE "TargetKind" = 'Section' AND "RawText" ~* '^Art(ikel|\.)';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "TargetKind",
                table: "CrossReferences",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValueSql: "'Section'",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);
        }
    }
}
