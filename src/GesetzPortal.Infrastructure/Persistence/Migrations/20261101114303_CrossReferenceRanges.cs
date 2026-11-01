using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CrossReferenceRanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRangeMember",
                table: "CrossReferences",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RangeStartNumber",
                table: "CrossReferences",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRangeMember",
                table: "CrossReferences");

            migrationBuilder.DropColumn(
                name: "RangeStartNumber",
                table: "CrossReferences");
        }
    }
}
