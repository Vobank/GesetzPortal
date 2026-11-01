using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LawLastCheckedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastCheckedAt",
                table: "Laws",
                type: "timestamp with time zone",
                nullable: true);

            // До этой миграции сверку отмечала только дата разбора
            migrationBuilder.Sql("""UPDATE "Laws" SET "LastCheckedAt" = "LastImportedAt";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastCheckedAt",
                table: "Laws");
        }
    }
}
