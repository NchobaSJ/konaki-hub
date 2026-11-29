using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceCalendarRemindersReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_bookings_ProviderId",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.AddColumn<int>(
                name: "BufferMinutes",
                schema: "marketplace",
                table: "bookings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                schema: "marketplace",
                table: "bookings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                schema: "marketplace",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CancelledByCustomer",
                schema: "marketplace",
                table: "bookings",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes",
                schema: "marketplace",
                table: "bookings",
                type: "integer",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.CreateTable(
                name: "booking_reminders",
                schema: "notifications",
                columns: table => new
                {
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Customer = table.Column<bool>(type: "boolean", nullable: false),
                    ReadyAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_reminders", x => new { x.BookingId, x.AppointmentAt, x.Customer });
                    table.ForeignKey(
                        name: "FK_booking_reminders_bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "marketplace",
                        principalTable: "bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_reviews",
                schema: "marketplace",
                columns: table => new
                {
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Comment = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Response = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_reviews", x => x.BookingId);
                    table.ForeignKey(
                        name: "FK_booking_reviews_bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "marketplace",
                        principalTable: "bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "provider_calendars",
                schema: "marketplace",
                columns: table => new
                {
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    NoticeMinutes = table.Column<int>(type: "integer", nullable: false),
                    BufferMinutes = table.Column<int>(type: "integer", nullable: false),
                    Opens = table.Column<DateTime[]>(type: "timestamp with time zone[]", nullable: false),
                    Closes = table.Column<DateTime[]>(type: "timestamp with time zone[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_provider_calendars", x => x.ProviderId);
                    table.ForeignKey(
                        name: "FK_provider_calendars_providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "marketplace",
                        principalTable: "providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO notifications.booking_reminders ("BookingId", "AppointmentAt", "Customer", "ReadyAt", "Attempts", "Status")
                SELECT b."Id", b."ProposedAt", party."Customer",
                       greatest(now(), b."ProposedAt" - interval '24 hours'), 0, 'Pending'
                FROM marketplace.bookings b CROSS JOIN (VALUES (true), (false)) party("Customer")
                WHERE b."Status" = 'Confirmed' AND b."ProposedAt" > now();
                """);

            migrationBuilder.CreateIndex(
                name: "IX_bookings_ProviderId_Status_ProposedAt",
                schema: "marketplace",
                table: "bookings",
                columns: new[] { "ProviderId", "Status", "ProposedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_booking_reminders_Status_ReadyAt",
                schema: "notifications",
                table: "booking_reminders",
                columns: new[] { "Status", "ReadyAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "booking_reminders",
                schema: "notifications");

            migrationBuilder.DropTable(
                name: "booking_reviews",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "provider_calendars",
                schema: "marketplace");

            migrationBuilder.DropIndex(
                name: "IX_bookings_ProviderId_Status_ProposedAt",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "BufferMinutes",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "CancelledByCustomer",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "DurationMinutes",
                schema: "marketplace",
                table: "bookings");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_ProviderId",
                schema: "marketplace",
                table: "bookings",
                column: "ProviderId");
        }
    }
}
