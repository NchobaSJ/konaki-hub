using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Infrastructure.Persistence;

namespace Konaki.Identity.Infrastructure.Authentication;

public sealed class IdentitySetup(RoleManager<ApplicationRole> roles, UserManager<ApplicationUser> users,
    KonakiIdentityDbContext database, SessionService sessions)
{
    public async Task GrantFirstAdministratorAsync(string email, string password)
    {
        await using var transaction = await sessions.LockAsync(AdministrativeLock);
        var normalized = users.NormalizeEmail(email);
        var user = await users.Users.SingleOrDefaultAsync(item => item.NormalizedEmail == normalized);
        if (user is null || !SessionService.Eligible(user) || !await users.CheckPasswordAsync(user, password))
            throw new InvalidOperationException("An active, verified account and its password are required.");

        if (await users.IsInRoleAsync(user, "SuperAdmin")) return;
        var role = await roles.FindByNameAsync("SuperAdmin");
        if (role is null || await database.UserRoles.AnyAsync(item => item.RoleId == role.Id))
            throw new InvalidOperationException("Bootstrap is only available before the first SuperAdmin is assigned.");

        var result = await users.AddToRoleAsync(user, "SuperAdmin");
        if (!result.Succeeded) throw new InvalidOperationException("Unable to grant SuperAdmin.");
        sessions.Audit("bootstrap_superadmin", "succeeded", user.Id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public static readonly Guid AdministrativeLock = Guid.Parse("00000000-0000-0000-0000-000000000002");
}
