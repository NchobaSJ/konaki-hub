using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Konaki.Marketplace.Infrastructure.Migrations;

[DbContext(typeof(MarketplaceDbContext))]
[Migration("20261202090000_MarketplaceNotifications")]
public sealed class MarketplaceNotifications : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE notifications.marketplace_notices (
            "Id" uuid PRIMARY KEY,
            "AccountId" uuid NOT NULL,
            "JobId" uuid,
            "Kind" text NOT NULL,
            "JobTitle" text NOT NULL,
            "Href" text,
            "CreatedAt" timestamptz NOT NULL,
            "ReadAt" timestamptz
        );
        CREATE INDEX "IX_marketplace_notices_AccountId_ReadAt_CreatedAt"
            ON notifications.marketplace_notices ("AccountId", "ReadAt", "CreatedAt");
        CREATE INDEX "IX_marketplace_notices_JobId" ON notifications.marketplace_notices ("JobId");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE notifications.marketplace_notices");
}
