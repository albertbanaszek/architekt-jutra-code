using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Aj.Api.Migrations
{
    /// <inheritdoc />
    public partial class Users : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "user_seq");

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('user_seq')"),
                    username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(72)", maxLength: 72, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_permissions",
                columns: table => new
                {
                    permission = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    user_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_permissions", x => new { x.user_id, x.permission });
                    table.ForeignKey(
                        name: "fk_user_permissions_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "users",
                columns: new[] { "id", "created_at", "password_hash", "updated_at", "username" },
                values: new object[,]
                {
                    { 1L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "$2b$10$pFtf9GpDPxg5LFpJQzaPTupktdcoZ19j7RFIfxwwEEE8On2jXW0Ie", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "viewer" },
                    { 2L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "$2b$10$L3aaFyIeCFm9GuTkmEOIW.ugjJWWp8oHwC67BReVpSQyCzN8KAxqu", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "editor" },
                    { 3L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "$2b$10$ZOxSKoTFDBfoGi6GCkRuZuKInCADEKJfpyOQQSkgJjOZpPgWLNUqO", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "admin" }
                });

            migrationBuilder.InsertData(
                table: "user_permissions",
                columns: new[] { "permission", "user_id" },
                values: new object[,]
                {
                    { "READ", 1L },
                    { "EDIT", 2L },
                    { "READ", 2L },
                    { "EDIT", 3L },
                    { "PLUGIN_MANAGEMENT", 3L },
                    { "READ", 3L }
                });

            migrationBuilder.CreateIndex(
                name: "uk_users_username",
                table: "users",
                column: "username",
                unique: true);

            // HasData wstawia jawne id (1–3) bez ruszania sekwencji — ustaw kursor,
            // by pierwszy insert użytkownika z aplikacji nie kolidował (PK violation).
            migrationBuilder.Sql(
                "SELECT setval('user_seq', (SELECT MAX(id) FROM users))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_permissions");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropSequence(
                name: "user_seq");
        }
    }
}
