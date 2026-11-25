using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Konaki.Identity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BackfillPersonalRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO identity.user_roles ("UserId", "RoleId")
                SELECT users."Id", roles."Id"
                FROM identity.users CROSS JOIN identity.roles
                WHERE roles."NormalizedName" = 'USER'
                ON CONFLICT DO NOTHING
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Membership provenance is not recorded, so retain baseline personal access.
        }
    }
}
