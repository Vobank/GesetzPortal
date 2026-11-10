using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GesetzPortal.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountsIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerAccounts_Email",
                table: "CustomerAccounts");

            // «Версия входа» заменяется «печатью безопасности» Identity; счётчик неудачных попыток — новый, с нуля
            // (EF предложил переименовать столбец — это было бы неверно)
            migrationBuilder.DropColumn(
                name: "SessionVersion",
                table: "CustomerAccounts");

            migrationBuilder.AddColumn<int>(
                name: "AccessFailedCount",
                table: "CustomerAccounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "CustomerAccounts",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(254)",
                oldMaxLength: 254,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConcurrencyStamp",
                table: "CustomerAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EmailConfirmed",
                table: "CustomerAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "CustomerAccounts",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "de");

            migrationBuilder.AddColumn<bool>(
                name: "LockoutEnabled",
                table: "CustomerAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LockoutEnd",
                table: "CustomerAccounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedEmail",
                table: "CustomerAccounts",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedUserName",
                table: "CustomerAccounts",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordHash",
                table: "CustomerAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                table: "CustomerAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PhoneNumberConfirmed",
                table: "CustomerAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SecurityStamp",
                table: "CustomerAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TwoFactorEnabled",
                table: "CustomerAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "UserName",
                table: "CustomerAccounts",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AccountClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountClaims_CustomerAccounts_UserId",
                        column: x => x.UserId,
                        principalTable: "CustomerAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AccountLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AccountLogins_CustomerAccounts_UserId",
                        column: x => x.UserId,
                        principalTable: "CustomerAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AccountPasskeys",
                columns: table => new
                {
                    CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1024, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Data = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountPasskeys", x => x.CredentialId);
                    table.ForeignKey(
                        name: "FK_AccountPasskeys_CustomerAccounts_UserId",
                        column: x => x.UserId,
                        principalTable: "CustomerAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AccountTokens",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AccountTokens_CustomerAccounts_UserId",
                        column: x => x.UserId,
                        principalTable: "CustomerAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Прежние аккаунты (вход по ссылке из письма — адрес этим подтверждён): имя входа = e-mail, своя «печать
            // безопасности» (старые cookie входа перестают действовать — нужно войти заново), язык — последнего дела или
            // заказа. Пароля нет: его задают через «Забыли пароль» (D73)
            migrationBuilder.Sql("""
                UPDATE "CustomerAccounts" a SET
                    "UserName" = COALESCE(a."Email", 'deleted-' || replace(a."Id"::text, '-', '')),
                    "NormalizedUserName" = upper(COALESCE(a."Email", 'deleted-' || replace(a."Id"::text, '-', ''))),
                    "NormalizedEmail" = upper(a."Email"),
                    "EmailConfirmed" = a."Email" IS NOT NULL,
                    "SecurityStamp" = replace(gen_random_uuid()::text, '-', ''),
                    "ConcurrencyStamp" = gen_random_uuid()::text,
                    "LockoutEnabled" = true,
                    "Language" = COALESCE(
                        (SELECT c."Language" FROM "ConsultationCases" c WHERE c."AccountId" = a."Id" ORDER BY c."CreatedAt" DESC LIMIT 1),
                        (SELECT o."Language" FROM "PackageOrders" o WHERE o."AccountId" = a."Id" ORDER BY o."CreatedAt" DESC LIMIT 1),
                        'de');
                """);

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "CustomerAccounts",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAccounts_EmailConfirmed_CreatedAt",
                table: "CustomerAccounts",
                columns: new[] { "EmailConfirmed", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "CustomerAccounts",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountClaims_UserId",
                table: "AccountClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountLogins_UserId",
                table: "AccountLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountPasskeys_UserId",
                table: "AccountPasskeys",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountClaims");

            migrationBuilder.DropTable(
                name: "AccountLogins");

            migrationBuilder.DropTable(
                name: "AccountPasskeys");

            migrationBuilder.DropTable(
                name: "AccountTokens");

            migrationBuilder.DropIndex(
                name: "EmailIndex",
                table: "CustomerAccounts");

            migrationBuilder.DropIndex(
                name: "IX_CustomerAccounts_EmailConfirmed_CreatedAt",
                table: "CustomerAccounts");

            migrationBuilder.DropIndex(
                name: "UserNameIndex",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "EmailConfirmed",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "LockoutEnabled",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "LockoutEnd",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "NormalizedEmail",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "NormalizedUserName",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "PasswordHash",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "PhoneNumberConfirmed",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "SecurityStamp",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "TwoFactorEnabled",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "UserName",
                table: "CustomerAccounts");

            migrationBuilder.DropColumn(
                name: "AccessFailedCount",
                table: "CustomerAccounts");

            migrationBuilder.AddColumn<int>(
                name: "SessionVersion",
                table: "CustomerAccounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "CustomerAccounts",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAccounts_Email",
                table: "CustomerAccounts",
                column: "Email",
                unique: true);
        }
    }
}
