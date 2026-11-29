using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceDirectRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ListingId",
                schema: "marketplace",
                table: "jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestType",
                schema: "marketplace",
                table: "jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetProviderId",
                schema: "marketplace",
                table: "jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_jobs_ListingId",
                schema: "marketplace",
                table: "jobs",
                column: "ListingId");

            migrationBuilder.CreateIndex(
                name: "IX_jobs_TargetProviderId_CreatedAt",
                schema: "marketplace",
                table: "jobs",
                columns: new[] { "TargetProviderId", "CreatedAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_RequestTarget",
                schema: "marketplace",
                table: "jobs",
                sql: "(\"TargetProviderId\" IS NULL AND \"ListingId\" IS NULL AND \"RequestType\" IS NULL)\nOR (\"TargetProviderId\" IS NOT NULL AND \"RequestType\" IS NOT NULL\n    AND \"RequestType\" IN ('Quotation', 'Booking', 'Custom'))");

            migrationBuilder.AddForeignKey(
                name: "FK_jobs_offerings_ListingId",
                schema: "marketplace",
                table: "jobs",
                column: "ListingId",
                principalSchema: "marketplace",
                principalTable: "offerings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_jobs_providers_TargetProviderId",
                schema: "marketplace",
                table: "jobs",
                column: "TargetProviderId",
                principalSchema: "marketplace",
                principalTable: "providers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_jobs_offerings_ListingId",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropForeignKey(
                name: "FK_jobs_providers_TargetProviderId",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "IX_jobs_ListingId",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "IX_jobs_TargetProviderId_CreatedAt",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Jobs_RequestTarget",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "ListingId",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "RequestType",
                schema: "marketplace",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "TargetProviderId",
                schema: "marketplace",
                table: "jobs");
        }
    }
}
