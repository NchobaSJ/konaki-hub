using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Konaki.Identity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IdentityAccessFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "refresh_sessions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    SecurityStamp = table.Column<string>(type: "text", nullable: false),
                    Workspace = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevocationReason = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_refresh_sessions_users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "security_events",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: true),
                    EventType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_security_events", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConsumedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReplacedByTokenId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_tokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_refresh_tokens_refresh_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "identity",
                        principalTable: "refresh_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "identity",
                table: "roles",
                columns: new[] { "Id", "ConcurrencyStamp", "CreatedAt", "Description", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e01"), "konaki-built-in-1", new DateTime(2026, 11, 25, 0, 0, 0, 0, DateTimeKind.Utc), "Personal account", "User", "USER" },
                    { new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e02"), "konaki-built-in-2", new DateTime(2026, 11, 25, 0, 0, 0, 0, DateTimeKind.Utc), "Platform owner", "SuperAdmin", "SUPERADMIN" },
                    { new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e03"), "konaki-built-in-3", new DateTime(2026, 11, 25, 0, 0, 0, 0, DateTimeKind.Utc), "Delegated platform administration", "PlatformAdmin", "PLATFORMADMIN" },
                    { new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e04"), "konaki-built-in-4", new DateTime(2026, 11, 25, 0, 0, 0, 0, DateTimeKind.Utc), "Account support", "SupportAgent", "SUPPORTAGENT" },
                    { new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e05"), "konaki-built-in-5", new DateTime(2026, 11, 25, 0, 0, 0, 0, DateTimeKind.Utc), "Read-only security oversight", "Auditor", "AUDITOR" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_refresh_sessions_UserId_RevokedAt",
                schema: "identity",
                table: "refresh_sessions",
                columns: new[] { "UserId", "RevokedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_SessionId",
                schema: "identity",
                table: "refresh_tokens",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_TokenHash",
                schema: "identity",
                table: "refresh_tokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_security_events_CreatedAt",
                schema: "identity",
                table: "security_events",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_security_events_UserId_CreatedAt",
                schema: "identity",
                table: "security_events",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "refresh_tokens",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "security_events",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "refresh_sessions",
                schema: "identity");

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "roles",
                keyColumn: "Id",
                keyValue: new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e01"));

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "roles",
                keyColumn: "Id",
                keyValue: new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e02"));

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "roles",
                keyColumn: "Id",
                keyValue: new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e03"));

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "roles",
                keyColumn: "Id",
                keyValue: new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e04"));

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "roles",
                keyColumn: "Id",
                keyValue: new Guid("8eed5e06-97a2-43ec-a158-ae4ac9f56e05"));
        }
    }
}
