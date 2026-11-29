using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceFreemium : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsTrial",
                schema: "billing",
                table: "subscription_terms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TrialUsed",
                schema: "marketplace",
                table: "providers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "UsageAnchor",
                schema: "marketplace",
                table: "providers",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "BidLimit",
                schema: "billing",
                table: "plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ContactReveal",
                schema: "billing",
                table: "plans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DirectQuoteLimit",
                schema: "billing",
                table: "plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ListingLimit",
                schema: "billing",
                table: "plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PortfolioLimit",
                schema: "billing",
                table: "plans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "contact_reveals",
                schema: "marketplace",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevealedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Methods = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contact_reveals", x => new { x.ProviderId, x.JobId });
                    table.ForeignKey(
                        name: "FK_contact_reveals_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_contact_reveals_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "job_contacts",
                schema: "marketplace",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    Phone = table.Column<string>(type: "text", nullable: true),
                    WhatsApp = table.Column<string>(type: "text", nullable: true),
                    Email = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_contacts", x => x.JobId);
                    table.ForeignKey(
                        name: "FK_job_contacts_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Basic",
                columns: new[] { "BidLimit", "CategoryLimit", "ContactReveal", "DirectQuoteLimit", "ListingLimit", "MonthlyPrice", "Name", "PortfolioLimit" },
                values: new object[] { 15, 3, false, null, 15, 30m, "Starter", 30 });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "CategoryAddOn",
                columns: new[] { "BidLimit", "ContactReveal", "DirectQuoteLimit", "Enabled", "ListingLimit", "PortfolioLimit" },
                values: new object[] { null, false, null, false, null, 0 });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Pro",
                columns: new[] { "BidLimit", "ContactReveal", "DirectQuoteLimit", "ListingLimit", "PortfolioLimit" },
                values: new object[] { null, true, null, null, 100 });

            migrationBuilder.InsertData(
                schema: "billing",
                table: "plans",
                columns: new[] { "Code", "BidLimit", "CategoryLimit", "ContactReveal", "DirectQuoteLimit", "Enabled", "ExtraCategories", "ListingLimit", "MatchingEmail", "MatchingInApp", "MonthlyPrice", "Name", "PortfolioLimit", "ProfileAnalytics" },
                values: new object[] { "Free", 0, 1, false, 3, true, 0, 2, false, false, 0m, "Free Forever", 6, true });

            migrationBuilder.CreateIndex(
                name: "IX_contact_reveals_JobId",
                schema: "marketplace",
                table: "contact_reveals",
                column: "JobId");
            migrationBuilder.Sql("""
                UPDATE marketplace.providers p SET "TrialUsed" = true, "UsageAnchor" = u."CreatedAt"
                    FROM identity.users u WHERE p."OwnerId" = u."Id";
                UPDATE marketplace.providers SET "TrialUsed" = true, "UsageAnchor" = now() WHERE NOT "TrialUsed";
                UPDATE billing.subscription_terms SET "CategoryLimit" = 3
                    WHERE "Plan" = 'Basic' AND "EndsAt" > now() AND "CategoryLimit" < 3;
                INSERT INTO billing.subscription_terms
                    ("Id", "ProviderId", "Plan", "StartsAt", "EndsAt", "Categories", "Complimentary", "IsTrial", "AddOnCount")
                SELECT p."Id", p."Id", 'Pro', p."TrialEndsAt" - interval '14 days', p."TrialEndsAt",
                    ARRAY[]::text[], true, true, 0
                FROM marketplace.providers p
                WHERE p."TrialEndsAt" > now() AND NOT EXISTS (
                    SELECT 1 FROM billing.subscription_terms t WHERE t."ProviderId" = p."Id");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM billing.subscription_terms WHERE "IsTrial";""");
            migrationBuilder.DropTable(
                name: "contact_reveals",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "job_contacts",
                schema: "marketplace");

            migrationBuilder.DeleteData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Free");

            migrationBuilder.DropColumn(
                name: "IsTrial",
                schema: "billing",
                table: "subscription_terms");

            migrationBuilder.DropColumn(
                name: "TrialUsed",
                schema: "marketplace",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "UsageAnchor",
                schema: "marketplace",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "BidLimit",
                schema: "billing",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "ContactReveal",
                schema: "billing",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "DirectQuoteLimit",
                schema: "billing",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "ListingLimit",
                schema: "billing",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "PortfolioLimit",
                schema: "billing",
                table: "plans");

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Basic",
                columns: new[] { "CategoryLimit", "MonthlyPrice", "Name" },
                values: new object[] { 2, 25m, "Basic" });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "CategoryAddOn",
                column: "Enabled",
                value: true);
        }
    }
}
