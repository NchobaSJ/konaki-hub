using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceBookingsAndTrial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<JsonDocument>(
                name: "Items",
                schema: "marketplace",
                table: "quotations",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<JsonDocument>(
                name: "Items",
                schema: "marketplace",
                table: "quotation_versions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TrialEndsAt",
                schema: "marketplace",
                table: "providers",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.Sql("""
                UPDATE marketplace.providers AS provider
                SET "TrialEndsAt" = account."CreatedAt" + interval '14 days'
                FROM identity.users AS account WHERE account."Id" = provider."OwnerId";
                """);

            migrationBuilder.AddColumn<bool>(
                name: "ProfileAnalytics",
                schema: "billing",
                table: "plans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "award_notices",
                schema: "notifications",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Selected = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EmailReadyAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EmailStatus = table.Column<string>(type: "text", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_award_notices", x => new { x.JobId, x.AccountId });
                    table.ForeignKey(
                        name: "FK_award_notices_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bookings",
                schema: "marketplace",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuotationId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bookings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bookings_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_bookings_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_bookings_quotations_QuotationId",
                        column: x => x.QuotationId,
                        principalSchema: "marketplace",
                        principalTable: "quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO marketplace.bookings ("Id", "QuotationId", "JobId", "ProviderId", "Status")
                SELECT "Id", "Id", "JobId", "ProviderId", 'AwaitingSchedule'
                FROM marketplace.quotations WHERE "Status" = 'Accepted';
                """);

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Basic",
                columns: new[] { "MonthlyPrice", "ProfileAnalytics" },
                values: new object[] { 25m, true });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "CategoryAddOn",
                column: "ProfileAnalytics",
                value: false);

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Pro",
                columns: new[] { "MonthlyPrice", "ProfileAnalytics" },
                values: new object[] { 70m, true });

            migrationBuilder.CreateIndex(
                name: "IX_award_notices_AccountId_CreatedAt",
                schema: "notifications",
                table: "award_notices",
                columns: new[] { "AccountId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_award_notices_EmailStatus_EmailReadyAt",
                schema: "notifications",
                table: "award_notices",
                columns: new[] { "EmailStatus", "EmailReadyAt" });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_JobId",
                schema: "marketplace",
                table: "bookings",
                column: "JobId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bookings_ProviderId",
                schema: "marketplace",
                table: "bookings",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_QuotationId",
                schema: "marketplace",
                table: "bookings",
                column: "QuotationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "award_notices",
                schema: "notifications");

            migrationBuilder.DropTable(
                name: "bookings",
                schema: "marketplace");

            migrationBuilder.DropColumn(
                name: "Items",
                schema: "marketplace",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "Items",
                schema: "marketplace",
                table: "quotation_versions");

            migrationBuilder.DropColumn(
                name: "TrialEndsAt",
                schema: "marketplace",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "ProfileAnalytics",
                schema: "billing",
                table: "plans");

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Basic",
                column: "MonthlyPrice",
                value: 50m);

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Pro",
                column: "MonthlyPrice",
                value: 120m);
        }
    }
}
