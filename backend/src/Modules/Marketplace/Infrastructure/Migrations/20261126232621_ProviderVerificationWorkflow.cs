using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProviderVerificationWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                schema: "marketplace",
                table: "providers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "provider_verifications",
                schema: "marketplace",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ObjectKey = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Reason = table.Column<string>(type: "text", nullable: true),
                    ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EmailSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RetryEmailAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_provider_verifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_provider_verifications_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_provider_verifications_EmailSentAt_RetryEmailAt_ReviewedAt",
                schema: "marketplace",
                table: "provider_verifications",
                columns: new[] { "EmailSentAt", "RetryEmailAt", "ReviewedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_provider_verifications_OwnerId_SubmittedAt",
                schema: "marketplace",
                table: "provider_verifications",
                columns: new[] { "OwnerId", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_provider_verifications_ProviderId",
                schema: "marketplace",
                table: "provider_verifications",
                column: "ProviderId",
                unique: true,
                filter: " \"Status\" = 'Pending' ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "provider_verifications",
                schema: "marketplace");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                schema: "marketplace",
                table: "providers");
        }
    }
}
