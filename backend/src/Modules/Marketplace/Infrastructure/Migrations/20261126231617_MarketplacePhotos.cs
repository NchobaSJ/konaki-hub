using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplacePhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "photos",
                schema: "marketplace",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    Purpose = table.Column<string>(type: "text", nullable: false),
                    OriginalName = table.Column<string>(type: "text", nullable: false),
                    ObjectKey = table.Column<string>(type: "text", nullable: false),
                    ThumbnailKey = table.Column<string>(type: "text", nullable: false),
                    ContentType = table.Column<string>(type: "text", nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    Checksum = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photos", x => x.Id);
                    table.CheckConstraint("CK_Photos_Parent", "(\"ProviderId\" IS NOT NULL AND \"JobId\" IS NULL) OR (\"ProviderId\" IS NULL AND \"JobId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_photos_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "marketplace",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photos_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_photos_JobId_DeletedAt",
                schema: "marketplace",
                table: "photos",
                columns: new[] { "JobId", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_photos_ProviderId_Purpose_DeletedAt",
                schema: "marketplace",
                table: "photos",
                columns: new[] { "ProviderId", "Purpose", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_photos_Status_CreatedAt",
                schema: "marketplace",
                table: "photos",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "photos",
                schema: "marketplace");
        }
    }
}
