using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceQuotationVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AcceptedAt",
                schema: "marketplace",
                table: "quotations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeRequest",
                schema: "marketplace",
                table: "quotations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                schema: "marketplace",
                table: "quotations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ValidUntil",
                schema: "marketplace",
                table: "quotations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "marketplace",
                table: "quotations",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "quotation_versions",
                schema: "marketplace",
                columns: table => new
                {
                    QuotationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    ValidUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChangeRequest = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_versions", x => new { x.QuotationId, x.Version });
                    table.ForeignKey(
                        name: "FK_quotation_versions_quotations_QuotationId",
                        column: x => x.QuotationId,
                        principalSchema: "marketplace",
                        principalTable: "quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_quotations_JobId",
                schema: "marketplace",
                table: "quotations",
                column: "JobId",
                unique: true,
                filter: " \"Status\" = 'Accepted' ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "quotation_versions",
                schema: "marketplace");

            migrationBuilder.DropIndex(
                name: "IX_quotations_JobId",
                schema: "marketplace",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                schema: "marketplace",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "ChangeRequest",
                schema: "marketplace",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "marketplace",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                schema: "marketplace",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "marketplace",
                table: "quotations");
        }
    }
}
