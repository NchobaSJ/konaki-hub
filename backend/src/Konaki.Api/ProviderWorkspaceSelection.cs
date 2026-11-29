using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Presentation;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

public sealed class ProviderWorkspaceSelection(KonakiIdentityDbContext identity) : IProviderWorkspace
{
    public Task<bool> IsSelectedAsync(Guid account, Guid session, CancellationToken ct) =>
        identity.AccessSessions.AnyAsync(row => row.Id == session && row.UserId == account
            && row.Workspace == "provider" && row.RevokedAt == null, ct);
}
