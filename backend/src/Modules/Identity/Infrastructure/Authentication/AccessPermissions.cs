using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Konaki.Identity.Infrastructure.Persistence;

namespace Konaki.Identity.Infrastructure.Authentication;

public static class PermissionCatalogue
{
    public const string Claim = "konaki.permission";
    public static readonly string[] Personal = [
        "identity.profile.read.self", "identity.profile.update.self", "identity.password.change.self",
        "identity.sessions.read.self", "identity.sessions.revoke.self",
        "identity.workspaces.read.self", "identity.workspaces.switch.self",
    ];
    public static readonly string[] Administrative = [
        "identity.users.read", "identity.users.status.manage", "identity.users.roles.read",
        "identity.users.roles.assign", "identity.users.roles.revoke", "identity.roles.read",
        "marketplace.providers.review", "marketplace.media.review", "marketplace.verification.review", "identity.roles.create", "identity.roles.update", "identity.roles.delete",
        "marketplace.jobs.moderate",
        "identity.permissions.read", "identity.roles.permissions.manage", "identity.audit.read",
    ];
    public static readonly string[] Keys = [.. Personal, .. Administrative];
    public static readonly IReadOnlyDictionary<string, string[]> BuiltIn = new Dictionary<string, string[]>
    {
        ["User"] = [],
        ["SuperAdmin"] = Administrative,
        ["PlatformAdmin"] = [.. Administrative.Where(key => key != "identity.audit.read")],
        ["SupportAgent"] = ["identity.users.read", "identity.users.roles.read"],
        ["Auditor"] = ["identity.users.read", "identity.roles.read", "identity.permissions.read", "identity.audit.read"],
    };
}

public sealed record PermissionRequirement(string Key) : IAuthorizationRequirement;

public sealed class PermissionHandler(AccessPermissions permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && (await permissions.GetAsync(context.User.UserId())).Permissions.Contains(requirement.Key))
            context.Succeed(requirement);
    }
}

public sealed class AccessPermissions(KonakiIdentityDbContext database)
{
    public async Task<(string[] Roles, string[] Permissions)> GetAsync(Guid userId)
    {
        var roles = from membership in database.UserRoles
                    join role in database.Roles on membership.RoleId equals role.Id
                    where membership.UserId == userId
                    select role;
        var names = await roles.Select(role => role.Name!).ToArrayAsync();
        var custom = await (from role in roles
                            join claim in database.RoleClaims on role.Id equals claim.RoleId
                            where claim.ClaimType == PermissionCatalogue.Claim
                            select claim.ClaimValue!).ToArrayAsync();
        var keys = names.SelectMany(name => PermissionCatalogue.BuiltIn.GetValueOrDefault(name) ?? []);
        return (names, PermissionCatalogue.Personal.Concat(keys)
            .Concat(custom.Intersect(PermissionCatalogue.Administrative)).Distinct().Order().ToArray());
    }
}
