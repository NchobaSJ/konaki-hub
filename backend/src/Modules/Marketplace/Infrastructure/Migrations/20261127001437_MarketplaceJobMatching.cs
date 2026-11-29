using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceJobMatching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "notifications");

            migrationBuilder.AddColumn<bool>(
                name: "MatchingEmail",
                schema: "marketplace",
                table: "providers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MatchingInApp",
                schema: "marketplace",
                table: "providers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MatchingEmail",
                schema: "billing",
                table: "plans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MatchingInApp",
                schema: "billing",
                table: "plans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "job_matches",
                schema: "notifications",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    InApp = table.Column<bool>(type: "boolean", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EmailStatus = table.Column<string>(type: "text", nullable: false),
                    EmailReadyAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EmailAttempts = table.Column<int>(type: "integer", nullable: false),
                    EmailSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_matches", x => new { x.JobId, x.ProviderId });
                    table.ForeignKey(
                        name: "FK_job_matches_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_job_matches_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "job_published_outbox",
                schema: "marketplace",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    Cursor = table.Column<Guid>(type: "uuid", nullable: false),
                    ReadyAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Failed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_published_outbox", x => x.JobId);
                    table.ForeignKey(
                        name: "FK_job_published_outbox_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Basic",
                columns: new[] { "MatchingEmail", "MatchingInApp" },
                values: new object[] { false, false });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "CategoryAddOn",
                columns: new[] { "MatchingEmail", "MatchingInApp" },
                values: new object[] { false, false });

            migrationBuilder.UpdateData(
                schema: "billing",
                table: "plans",
                keyColumn: "Code",
                keyValue: "Pro",
                columns: new[] { "MatchingEmail", "MatchingInApp" },
                values: new object[] { true, true });

            migrationBuilder.CreateIndex(
                name: "IX_job_matches_EmailStatus_EmailReadyAt",
                schema: "notifications",
                table: "job_matches",
                columns: new[] { "EmailStatus", "EmailReadyAt" });

            migrationBuilder.CreateIndex(
                name: "IX_job_matches_ProviderId_CreatedAt",
                schema: "notifications",
                table: "job_matches",
                columns: new[] { "ProviderId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_job_published_outbox_FinishedAt_ReadyAt",
                schema: "marketplace",
                table: "job_published_outbox",
                columns: new[] { "FinishedAt", "ReadyAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "job_matches",
                schema: "notifications");

            migrationBuilder.DropTable(
                name: "job_published_outbox",
                schema: "marketplace");

            migrationBuilder.DropColumn(
                name: "MatchingEmail",
                schema: "marketplace",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "MatchingInApp",
                schema: "marketplace",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "MatchingEmail",
                schema: "billing",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "MatchingInApp",
                schema: "billing",
                table: "plans");
        }
    }
}
