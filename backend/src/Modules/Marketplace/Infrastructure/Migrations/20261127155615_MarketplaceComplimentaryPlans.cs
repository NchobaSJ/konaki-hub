using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceComplimentaryPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Complimentary",
                schema: "billing",
                table: "subscription_terms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "GrantedBy",
                schema: "billing",
                table: "subscription_terms",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RevokedBy",
                schema: "billing",
                table: "subscription_terms",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Complimentary",
                schema: "billing",
                table: "subscription_terms");

            migrationBuilder.DropColumn(
                name: "GrantedBy",
                schema: "billing",
                table: "subscription_terms");

            migrationBuilder.DropColumn(
                name: "RevokedBy",
                schema: "billing",
                table: "subscription_terms");
        }
    }
}
