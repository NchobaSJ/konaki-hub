using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Infrastructure.Authentication;
using Konaki.Marketplace.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

public sealed class MarketplaceWorkspaces(MarketplaceDbContext database) : IWorkspaceContributor
{
    public async Task<WorkspaceDescriptor[]> DiscoverAsync(Guid userId, IReadOnlyCollection<string> permissions) =>
        await database.Providers.AnyAsync(row => row.OwnerId == userId)
            ? [new("provider", "Provider", "Provider Workspace")] : [];
}
