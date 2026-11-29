using System.ComponentModel.DataAnnotations;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Domain.Enums;
using Konaki.Identity.Infrastructure.Authentication;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Identity.Presentation.Controllers;

[ApiController, Route("api/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdministrationController(KonakiIdentityDbContext database, UserManager<ApplicationUser> users,
    RoleManager<ApplicationRole> roles, AccessPermissions access, SessionService sessions) : ControllerBase
{
    [HttpGet("users"), Authorize(Policy = "identity.users.read")]
    public async Task<IActionResult> ListUsers([FromQuery, StringLength(200)] string? search,
        AccountStatus? status, bool? emailConfirmed, int page = 1, int pageSize = 20)
    {
        var query = database.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(user => user.NormalizedEmail!.Contains(term)
                || user.FirstName.ToUpper().Contains(term) || user.LastName.ToUpper().Contains(term));
        }
        if (status is { } state) query = query.Where(user => user.Status == state);
        if (emailConfirmed is { } confirmed) query = query.Where(user => user.EmailConfirmed == confirmed);
        var total = await query.CountAsync();
        var (skip, take) = Pagination(page, pageSize);
        var rows = await query.OrderBy(user => user.NormalizedEmail).ThenBy(user => user.Id)
            .Skip(skip).Take(take).ToArrayAsync();
        var ids = rows.Select(user => user.Id).ToArray();
        var memberships = await (from membership in database.UserRoles
            join role in database.Roles on membership.RoleId equals role.Id
            where ids.Contains(membership.UserId)
            select new { membership.UserId, role.Name }).ToListAsync();
        return Ok(new { Total = total, Items = rows.Select(user =>
            SafeUser(user, memberships.Where(item => item.UserId == user.Id).Select(item => item.Name!))) });
    }

    [HttpGet("users/{userId:guid}"), Authorize(Policy = "identity.users.read")]
    public async Task<IActionResult> GetUser(Guid userId)
    {
        var user = await database.Users.FindAsync(userId);
        return user is null ? NotFound() : Ok(SafeUser(user, await users.GetRolesAsync(user)));
    }

    [HttpGet("users/{userId:guid}/roles"), Authorize(Policy = "identity.users.roles.read")]
    public async Task<IActionResult> UserRoles(Guid userId) =>
        !await database.Users.AnyAsync(user => user.Id == userId) ? NotFound()
        : Ok(await (from membership in database.UserRoles
                    join role in database.Roles on membership.RoleId equals role.Id
                    where membership.UserId == userId
                    select new { role.Id, role.Name }).ToArrayAsync());

    [HttpPost("users/{userId:guid}/roles"), Authorize(Policy = "identity.users.roles.assign")]
    public Task<IActionResult> AssignRole(Guid userId, RoleAssignment request) =>
        ChangeMembership(userId, request.RoleId, true);

    [HttpDelete("users/{userId:guid}/roles/{roleId:guid}"), Authorize(Policy = "identity.users.roles.revoke")]
    public Task<IActionResult> RevokeRole(Guid userId, Guid roleId) => ChangeMembership(userId, roleId, false);

    private async Task<IActionResult> ChangeMembership(Guid userId, Guid roleId, bool assigning)
    {
        if (userId == User.UserId()) return Forbid();
        await using var transaction = await sessions.LockAsync(IdentitySetup.AdministrativeLock);
        var grant = await GetGrant(assigning ? "identity.users.roles.assign" : "identity.users.roles.revoke");
        if (grant is null) return Forbid();
        var user = await database.Users.FindAsync(userId);
        var role = await database.Roles.FindAsync(roleId);
        if (user is null || role is null) return NotFound();
        if (!await CanManageUser(user, grant.Value) || !await CanManageRole(role, grant.Value)) return Forbid();
        if (role.Name == "User") return Conflict(new { message = "The personal role is protected." });
        if (role.Name == "SuperAdmin" && assigning && !SessionService.Eligible(user))
            return Conflict(new { message = "SuperAdmin requires an active verified account." });
        var member = await users.IsInRoleAsync(user, role.Name!);
        if (member == assigning) return NoContent();
        if (!assigning && role.Name == "SuperAdmin" && SessionService.Eligible(user) && !await HasOtherOwner(user.Id))
            return Conflict(new { message = "The last active SuperAdmin is protected." });
        var result = assigning ? await users.AddToRoleAsync(user, role.Name!) : await users.RemoveFromRoleAsync(user, role.Name!);
        if (!result.Succeeded) return Conflict(new { message = "Role assignment could not be changed." });
        await Audit(assigning ? "role_assigned" : "role_revoked", userId);
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpPatch("users/{userId:guid}/status"), Authorize(Policy = "identity.users.status.manage")]
    public async Task<IActionResult> UpdateStatus(Guid userId, StatusRequest request)
    {
        if (userId == User.UserId()) return Forbid();
        if (request.Status is not ("Active" or "Suspended" or "Disabled")) return BadRequest();
        var status = Enum.Parse<AccountStatus>(request.Status);
        await using var transaction = await sessions.LockAsync(IdentitySetup.AdministrativeLock);
        var grant = await GetGrant("identity.users.status.manage");
        if (grant is null) return Forbid();
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 2001))");
        var user = await database.Users.FindAsync(userId);
        if (user is null) return NotFound();
        if (!await CanManageUser(user, grant.Value)) return Forbid();
        if (status == AccountStatus.Active && !user.EmailConfirmed)
            return Conflict(new { message = "Email verification is required before activation." });
        if (status != AccountStatus.Active && SessionService.Eligible(user) && await users.IsInRoleAsync(user, "SuperAdmin")
            && !await HasOtherOwner(user.Id))
            return Conflict(new { message = "The last active SuperAdmin is protected." });
        user.Status = status;
        user.UpdatedAt = DateTime.UtcNow;
        if (!(await users.UpdateAsync(user)).Succeeded) return Conflict();
        if (status != AccountStatus.Active) await sessions.RevokeAsync(user.Id, null, "account_status");
        await Audit("status_updated", user.Id);
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpDelete("users/{userId:guid}"), Authorize(Policy = "identity.users.status.manage")]
    public Task<IActionResult> DeleteUser(Guid userId, DeleteUserRequest input,
        [FromServices] IAccountContentDeletion deletion, CancellationToken ct) =>
        DeleteUsers([userId], input.Email, deletion, ct);

    [HttpPost("users/bulk-delete"), Authorize(Policy = "identity.users.status.manage")]
    public Task<IActionResult> BulkDelete(BulkDeleteRequest input,
        [FromServices] IAccountContentDeletion deletion, CancellationToken ct)
    {
        if (input.Ids.Any(id => id == Guid.Empty) || input.Ids.Distinct().Count() != input.Ids.Length
            || input.Confirmation != $"DELETE {input.Ids.Length}")
            return Task.FromResult<IActionResult>(BadRequest(new { message = "Check the selected accounts and confirmation text." }));
        return DeleteUsers(input.Ids, null, deletion, ct);
    }

    private async Task<IActionResult> DeleteUsers(Guid[] ids, string? email, IAccountContentDeletion deletion, CancellationToken ct)
    {
        if (ids.Contains(User.UserId())) return Forbid();
        await using var transaction = await sessions.LockAsync(IdentitySetup.AdministrativeLock);
        var grant = await GetGrant("identity.users.status.manage");
        if (grant is null || !grant.Value.Roles.Contains("SuperAdmin")) return Forbid();

        foreach (var id in ids.Order())
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()}, 2001))", ct);
        var targets = await database.Users.Where(user => ids.Contains(user.Id)).OrderBy(user => user.Id).ToArrayAsync(ct);
        if (targets.Length != ids.Length)
            return NotFound(new { message = "One or more selected accounts no longer exist. Refresh your selection." });
        if (email is not null && !string.Equals(email.Trim(), targets[0].Email, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Enter the account’s email address to confirm deletion." });

        // The actor is an active SuperAdmin and cannot be included in this transaction.
        await deletion.DeleteAsync(ids, ct);
        foreach (var target in targets)
        {
            if (!(await users.DeleteAsync(target)).Succeeded) return Conflict();
            sessions.Audit("account_deleted", "succeeded", User.UserId(), User.SessionId());
        }
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    public sealed record DeleteUserRequest([Required, StringLength(254)] string Email);
    public sealed record BulkDeleteRequest([Required, MinLength(1), MaxLength(50)] Guid[] Ids,
        [Required, StringLength(12)] string Confirmation);

    [HttpGet("roles"), Authorize(Policy = "identity.roles.read")]
    public async Task<IActionResult> ListRoles() =>
        Ok((await database.Roles.OrderBy(role => role.Name).ToArrayAsync()).Select(SafeRole));

    [HttpGet("roles/{roleId:guid}"), Authorize(Policy = "identity.roles.read")]
    public async Task<IActionResult> GetRole(Guid roleId) =>
        await database.Roles.FindAsync(roleId) is { } role ? Ok(SafeRole(role)) : NotFound();

    [HttpPost("roles"), Authorize(Policy = "identity.roles.create")]
    public async Task<IActionResult> CreateRole(RoleRequest request)
    {
        await using var transaction = await sessions.LockAsync(IdentitySetup.AdministrativeLock);
        if (await GetGrant("identity.roles.create") is null) return Forbid();
        var role = new ApplicationRole { Id = Guid.NewGuid(), Name = request.Name.Trim(), Description = request.Description?.Trim() };
        if (!(await roles.CreateAsync(role)).Succeeded) return Conflict(new { message = "Role name is unavailable." });
        await Audit("role_created", role.Id);
        await transaction.CommitAsync();
        return CreatedAtAction(nameof(GetRole), new { roleId = role.Id }, SafeRole(role));
    }

    [HttpPatch("roles/{roleId:guid}"), Authorize(Policy = "identity.roles.update")]
    public Task<IActionResult> UpdateRole(Guid roleId, RoleRequest request) =>
        ModifyRole(roleId, "identity.roles.update", "role_updated", async role =>
        {
            role.Name = request.Name.Trim();
            role.Description = request.Description?.Trim();
            return await roles.UpdateAsync(role);
        });

    [HttpDelete("roles/{roleId:guid}"), Authorize(Policy = "identity.roles.delete")]
    public Task<IActionResult> DeleteRole(Guid roleId) =>
        ModifyRole(roleId, "identity.roles.delete", "role_deleted", async role =>
        {
            if (await database.UserRoles.AnyAsync(item => item.RoleId == role.Id))
                return IdentityResult.Failed(new IdentityError { Description = "Remove memberships before deleting this role." });
            return await roles.DeleteAsync(role);
        });

    [HttpGet("permissions"), Authorize(Policy = "identity.permissions.read")]
    public async Task<IActionResult> ListPermissions([FromQuery, StringLength(100)] string? search)
    {
        var associations = await (from claim in database.RoleClaims
                                  join role in database.Roles on claim.RoleId equals role.Id
                                  where claim.ClaimType == PermissionCatalogue.Claim
                                  select new { claim.ClaimValue, role.Name }).ToListAsync();
        return Ok(PermissionCatalogue.Keys.Where(key => string.IsNullOrWhiteSpace(search)
            || key.Contains(search, StringComparison.OrdinalIgnoreCase)).Select(key => new
            {
                Key = key, Name = string.Join(' ', key.Split('.').Skip(1)), Module = key.StartsWith("marketplace.") ? "Marketplace" : "Identity",
                Description = $"Allows {string.Join(' ', key.Split('.').Skip(1))}.",
                Roles = PermissionCatalogue.BuiltIn.Where(item => item.Value.Contains(key) || item.Key == "User" && PermissionCatalogue.Personal.Contains(key))
                    .Select(item => item.Key).Concat(associations.Where(item => item.ClaimValue == key).Select(item => item.Name!)).Distinct(),
            }));
    }

    [HttpGet("roles/{roleId:guid}/permissions"), Authorize(Policy = "identity.permissions.read")]
    public async Task<IActionResult> RolePermissions(Guid roleId) =>
        await database.Roles.FindAsync(roleId) is { } role ? Ok(await RoleKeys(role)) : NotFound();

    [HttpPut("roles/{roleId:guid}/permissions"), Authorize(Policy = "identity.roles.permissions.manage")]
    public async Task<IActionResult> UpdatePermissions(Guid roleId, PermissionRequest request)
    {
        if (request.Keys.Any(key => !PermissionCatalogue.Administrative.Contains(key))) return BadRequest();
        await using var transaction = await sessions.LockAsync(IdentitySetup.AdministrativeLock);
        var grant = await GetGrant("identity.roles.permissions.manage");
        if (grant is null || request.Keys.Except(grant.Value.Permissions).Any()) return Forbid();
        var role = await database.Roles.FindAsync(roleId);
        if (role is null) return NotFound();
        if (IsBuiltIn(role)) return Conflict(new { message = "Built-in roles are protected." });
        if (!await CanManageRole(role, grant.Value) || await IsOwnRole(role)) return Forbid();
        await database.RoleClaims.Where(claim => claim.RoleId == roleId && claim.ClaimType == PermissionCatalogue.Claim)
            .ExecuteDeleteAsync();
        database.RoleClaims.AddRange(request.Keys.Distinct().Select(key => new IdentityRoleClaim<Guid>
            { RoleId = roleId, ClaimType = PermissionCatalogue.Claim, ClaimValue = key }));
        await Audit("permissions_updated", roleId);
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpGet("security-events"), Authorize(Policy = "identity.audit.read")]
    public async Task<IActionResult> Events(Guid? userId, [FromQuery, StringLength(80)] string? eventType,
        [FromQuery, StringLength(32)] string? outcome, int page = 1, int pageSize = 20)
    {
        var query = database.SecurityEvents.AsNoTracking();
        if (userId is { } id) query = query.Where(item => item.UserId == id);
        if (!string.IsNullOrWhiteSpace(eventType)) query = query.Where(item => item.EventType.Contains(eventType));
        if (!string.IsNullOrWhiteSpace(outcome)) query = query.Where(item => item.Outcome == outcome);
        var (skip, take) = Pagination(page, pageSize);
        return Ok(new { Total = await query.CountAsync(), Items = await query.OrderByDescending(item => item.Id).Skip(skip).Take(take).ToArrayAsync() });
    }

    private async Task<IActionResult> ModifyRole(Guid roleId, string permission, string operation,
        Func<ApplicationRole, Task<IdentityResult>> change)
    {
        await using var transaction = await sessions.LockAsync(IdentitySetup.AdministrativeLock);
        var grant = await GetGrant(permission);
        if (grant is null) return Forbid();
        var role = await database.Roles.FindAsync(roleId);
        if (role is null) return NotFound();
        if (IsBuiltIn(role)) return Conflict(new { message = "Built-in roles are protected." });
        if (!await CanManageRole(role, grant.Value) || await IsOwnRole(role)) return Forbid();
        var result = await change(role);
        if (!result.Succeeded) return Conflict(new { message = result.Errors.FirstOrDefault()?.Description ?? "Role change failed." });
        await Audit(operation, roleId);
        await transaction.CommitAsync();
        return NoContent();
    }

    private async Task<(string[] Roles, string[] Permissions)?> GetGrant(string key)
    {
        var actor = await database.Users.FindAsync(User.UserId());
        if (actor is null || !SessionService.Eligible(actor)) return null;
        var grant = await access.GetAsync(actor.Id);
        return grant.Permissions.Contains(key) ? grant : null;
    }

    private async Task<bool> CanManageUser(ApplicationUser target, (string[] Roles, string[] Permissions) grant)
    {
        if (grant.Roles.Contains("SuperAdmin")) return true;
        var accessToTarget = await access.GetAsync(target.Id);
        return !accessToTarget.Roles.Any(role => role != "User" && PermissionCatalogue.BuiltIn.ContainsKey(role))
            && !accessToTarget.Permissions.Except(grant.Permissions).Any();
    }

    private async Task<bool> CanManageRole(ApplicationRole role, (string[] Roles, string[] Permissions) grant) =>
        grant.Roles.Contains("SuperAdmin") || !IsBuiltIn(role) && !(await RoleKeys(role)).Except(grant.Permissions).Any();

    private Task<bool> IsOwnRole(ApplicationRole role) =>
        database.UserRoles.AnyAsync(item => item.RoleId == role.Id && item.UserId == User.UserId());

    private async Task<string[]> RoleKeys(ApplicationRole role)
    {
        if (role.Name == "User") return PermissionCatalogue.Personal;
        if (IsBuiltIn(role)) return PermissionCatalogue.BuiltIn[role.Name!];
        return await database.RoleClaims.Where(claim => claim.RoleId == role.Id && claim.ClaimType == PermissionCatalogue.Claim)
            .Select(claim => claim.ClaimValue!).Where(key => PermissionCatalogue.Administrative.Contains(key)).ToArrayAsync();
    }

    private Task<bool> HasOtherOwner(Guid excluded) =>
        (from membership in database.UserRoles
         join role in database.Roles on membership.RoleId equals role.Id
         join user in database.Users on membership.UserId equals user.Id
         where role.Name == "SuperAdmin" && user.Id != excluded && user.EmailConfirmed && user.Status == AccountStatus.Active
         select user.Id).AnyAsync();

    private async Task Audit(string operation, Guid target)
    {
        sessions.Audit(operation, "succeeded", User.UserId(), User.SessionId(), target);
        await database.SaveChangesAsync();
    }

    private static bool IsBuiltIn(ApplicationRole role) => PermissionCatalogue.BuiltIn.ContainsKey(role.Name!);
    private static object SafeRole(ApplicationRole role) => new { role.Id, role.Name, role.Description, BuiltIn = IsBuiltIn(role) };
    private static object SafeUser(ApplicationUser user, IEnumerable<string> roles) => new
    {
        user.Id, user.FirstName, user.LastName, user.Email, user.EmailConfirmed,
        Status = user.Status.ToString(), user.CreatedAt, user.LastLoginAt, Roles = roles,
    };
    private static (int Skip, int Take) Pagination(int page, int size)
    {
        var take = Math.Clamp(size, 1, 100);
        return ((Math.Clamp(page, 1, 100000) - 1) * take, take);
    }
}

public sealed record RoleRequest([Required, StringLength(70)] string Name, [StringLength(250)] string? Description);
public sealed record RoleAssignment(Guid RoleId);
public sealed record StatusRequest([Required] string Status);
public sealed record PermissionRequest([Required, MaxLength(40)] string[] Keys);
