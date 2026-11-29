using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceSubscriptionNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "subscription_notices",
                schema: "billing",
                columns: table => new
                {
                    TermId = table.Column<Guid>(type: "uuid", nullable: false),
                    DaysBeforeEnd = table.Column<int>(type: "integer", nullable: false),
                    RetryAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscription_notices", x => new { x.TermId, x.DaysBeforeEnd });
                    table.ForeignKey(
                        name: "FK_subscription_notices_subscription_terms_TermId",
                        column: x => x.TermId,
                        principalSchema: "billing",
                        principalTable: "subscription_terms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_subscription_terms_EndsAt",
                schema: "billing",
                table: "subscription_terms",
                column: "EndsAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "subscription_notices",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_subscription_terms_EndsAt",
                schema: "billing",
                table: "subscription_terms");
        }
    }
}
