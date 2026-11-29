using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceFreemiumUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastCountedAt",
                schema: "marketplace",
                table: "profile_visits",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "daily_profile_views",
                schema: "marketplace",
                columns: table => new
                {
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Views = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_profile_views", x => new { x.ProviderId, x.Day });
                    table.ForeignKey(
                        name: "FK_daily_profile_views_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "quotation_usage",
                schema: "marketplace",
                columns: table => new
                {
                    QuotationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Direct = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_usage", x => x.QuotationId);
                    table.ForeignKey(
                        name: "FK_quotation_usage_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "subscription_messages",
                schema: "notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ReadyAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscription_messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_subscription_messages_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_quotation_usage_ProviderId_Direct_CreatedAt",
                schema: "marketplace",
                table: "quotation_usage",
                columns: new[] { "ProviderId", "Direct", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_subscription_messages_CompletedAt_ReadyAt",
                schema: "notifications",
                table: "subscription_messages",
                columns: new[] { "CompletedAt", "ReadyAt" });

            migrationBuilder.CreateIndex(
                name: "IX_subscription_messages_ProviderId",
                schema: "notifications",
                table: "subscription_messages",
                column: "ProviderId");
            migrationBuilder.Sql("""
                INSERT INTO marketplace.quotation_usage ("QuotationId", "ProviderId", "Direct", "CreatedAt")
                SELECT q."Id", q."ProviderId", j."TargetProviderId" IS NOT NULL, q."CreatedAt"
                FROM marketplace.quotations q JOIN marketplace.jobs j ON j."Id" = q."JobId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_profile_views",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "quotation_usage",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "subscription_messages",
                schema: "notifications");

            migrationBuilder.DropColumn(
                name: "LastCountedAt",
                schema: "marketplace",
                table: "profile_visits");
        }
    }
}
