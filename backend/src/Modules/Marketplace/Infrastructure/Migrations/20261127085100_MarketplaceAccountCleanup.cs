using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Konaki.Marketplace.Infrastructure.Migrations;

[DbContext(typeof(MarketplaceDbContext))]
[Migration("20261127085100_MarketplaceAccountCleanup")]
public sealed class MarketplaceAccountCleanup : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE marketplace.account_file_cleanup (
            "ObjectKey" text PRIMARY KEY,
            "RetryAt" timestamptz NOT NULL DEFAULT now()
        );

        ALTER TABLE marketplace.providers ADD CONSTRAINT "FK_providers_identity_owner"
            FOREIGN KEY ("OwnerId") REFERENCES identity.users ("Id") NOT VALID;
        ALTER TABLE marketplace.jobs ADD CONSTRAINT "FK_jobs_identity_customer"
            FOREIGN KEY ("CustomerId") REFERENCES identity.users ("Id") NOT VALID;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE marketplace.jobs DROP CONSTRAINT "FK_jobs_identity_customer";
        ALTER TABLE marketplace.providers DROP CONSTRAINT "FK_providers_identity_owner";
        DROP TABLE marketplace.account_file_cleanup;
        """);
}
