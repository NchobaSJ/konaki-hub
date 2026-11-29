using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceContactBlocking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Blocked",
                schema: "marketplace",
                table: "contact_reveals",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                schema: "marketplace",
                table: "contact_reveals",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Blocked",
                schema: "marketplace",
                table: "contact_reveals");

            migrationBuilder.DropColumn(
                name: "SessionId",
                schema: "marketplace",
                table: "contact_reveals");
        }
    }
}
