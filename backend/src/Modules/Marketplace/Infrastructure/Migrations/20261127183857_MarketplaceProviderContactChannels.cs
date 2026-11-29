using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Marketplace.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceProviderContactChannels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FacebookUrl",
                schema: "marketplace",
                table: "providers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SupportsWhatsApp",
                schema: "marketplace",
                table: "providers",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FacebookUrl",
                schema: "marketplace",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "SupportsWhatsApp",
                schema: "marketplace",
                table: "providers");
        }
    }
}
