using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceSimulatedBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.EnsureSchema(
                name: "payments");

            migrationBuilder.CreateTable(
                name: "plans",
                schema: "billing",
                columns: table => new
                {
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    MonthlyPrice = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CategoryLimit = table.Column<int>(type: "integer", nullable: true),
                    ExtraCategories = table.Column<int>(type: "integer", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plans", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "simulated_checkouts",
                schema: "payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "text", nullable: false),
                    Plan = table.Column<string>(type: "text", nullable: false),
                    PlanName = table.Column<string>(type: "text", nullable: false),
                    Method = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "text", nullable: false),
                    CategoryLimit = table.Column<int>(type: "integer", nullable: true),
                    ExtraCategories = table.Column<int>(type: "integer", nullable: false),
                    BaseTermId = table.Column<Guid>(type: "uuid", nullable: true),
                    Operation = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConfirmAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SettledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AppliedTermId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulated_checkouts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_simulated_checkouts_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "subscription_terms",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Plan = table.Column<string>(type: "text", nullable: false),
                    StartsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CategoryLimit = table.Column<int>(type: "integer", nullable: true),
                    AddOnCount = table.Column<int>(type: "integer", nullable: false),
                    Categories = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscription_terms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_subscription_terms_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "billing",
                table: "plans",
                columns: new[] { "Code", "CategoryLimit", "Enabled", "ExtraCategories", "MonthlyPrice", "Name" },
                values: new object[,]
                {
                    { "Basic", 2, true, 0, 50m, "Basic" },
                    { "CategoryAddOn", null, true, 2, 25m, "Basic category add-on" },
                    { "Pro", null, true, 0, 120m, "Pro" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_simulated_checkouts_ProviderId",
                schema: "payments",
                table: "simulated_checkouts",
                column: "ProviderId",
                unique: true,
                filter: " \"Status\" = 'Pending' ");

            migrationBuilder.CreateIndex(
                name: "IX_simulated_checkouts_ProviderId_IdempotencyKey",
                schema: "payments",
                table: "simulated_checkouts",
                columns: new[] { "ProviderId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_simulated_checkouts_Status_ConfirmAt_ExpiresAt",
                schema: "payments",
                table: "simulated_checkouts",
                columns: new[] { "Status", "ConfirmAt", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_subscription_terms_ProviderId_StartsAt_EndsAt",
                schema: "billing",
                table: "subscription_terms",
                columns: new[] { "ProviderId", "StartsAt", "EndsAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plans",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "simulated_checkouts",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "subscription_terms",
                schema: "billing");
        }
    }
}
