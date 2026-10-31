using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReferenceTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsExternal",
                table: "CrossReferences",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TargetKind",
                table: "CrossReferences",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValueSql: "'Section'");

            migrationBuilder.AddColumn<string>(
                name: "TargetLawName",
                table: "CrossReferences",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsExternal",
                table: "CrossReferences");

            migrationBuilder.DropColumn(
                name: "TargetKind",
                table: "CrossReferences");

            migrationBuilder.DropColumn(
                name: "TargetLawName",
                table: "CrossReferences");
        }
    }
}
