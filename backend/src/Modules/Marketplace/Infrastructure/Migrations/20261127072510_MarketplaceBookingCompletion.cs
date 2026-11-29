using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceBookingCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                schema: "marketplace",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletionRequestedAt",
                schema: "marketplace",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RescheduleAt",
                schema: "marketplace",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RescheduleByCustomer",
                schema: "marketplace",
                table: "bookings",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "marketplace",
                table: "bookings",
                type: "integer",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedAt",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "CompletionRequestedAt",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "RescheduleAt",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "RescheduleByCustomer",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "marketplace",
                table: "bookings");
        }
    }
}
