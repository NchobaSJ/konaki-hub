using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Infrastructure.Authentication;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Konaki.Identity.Presentation.Controllers;

[ApiController, Route("api/me/workspaces")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WorkspaceController(WorkspaceDiscovery discovery, KonakiIdentityDbContext database) : ControllerBase
{
    [HttpGet, Authorize(Policy = "identity.workspaces.read.self")]
    public async Task<IActionResult> List()
    {
        var session = await database.AccessSessions.FindAsync(User.SessionId());
        if (session is null) return Unauthorized();
        var workspaces = await discovery.AvailableAsync(User.UserId());
        return Ok(new { Workspaces = workspaces, CurrentWorkspace = workspaces.FirstOrDefault(item => item.Id == session.Workspace) ?? IdentityWorkspaces.Personal });
    }

    [HttpPost("switch"), Authorize(Policy = "identity.workspaces.switch.self")]
    public async Task<IActionResult> Switch(WorkspaceRequest request)
    {
        var workspaces = await discovery.AvailableAsync(User.UserId());
        var chosen = workspaces.FirstOrDefault(item => item.Id == request.WorkspaceId);
        if (chosen is null) return NotFound(new AccountError("workspace_unavailable", "This workspace is unavailable."));
        var session = await database.AccessSessions.FindAsync(User.SessionId());
        if (session is null) return Unauthorized();
        session.Workspace = chosen.Id;
        await database.SaveChangesAsync();
        return Ok(new { Workspaces = workspaces, CurrentWorkspace = chosen });
    }

}
