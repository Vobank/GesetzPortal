using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ErrorReportResolved : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ResolvedAt",
                table: "ErrorReports",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ErrorReports_PagePath",
                table: "ErrorReports",
                column: "PagePath");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ErrorReports_PagePath",
                table: "ErrorReports");

            migrationBuilder.DropColumn(
                name: "ResolvedAt",
                table: "ErrorReports");
        }
    }
}
