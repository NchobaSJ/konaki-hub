using Konaki.Identity.Application.DTOs;

namespace Konaki.Identity.Infrastructure.Authentication;

public interface IWorkspaceContributor
{
    Task<WorkspaceDescriptor[]> DiscoverAsync(Guid userId, IReadOnlyCollection<string> permissions);
}

public sealed class IdentityWorkspaces : IWorkspaceContributor
{
    public static readonly WorkspaceDescriptor Personal = new("personal", "Personal", "Personal Workspace");
    private static readonly WorkspaceDescriptor Administration = new("administration", "Administration", "Platform Administration");
    private static readonly string[] AdministrationRead = [
        "identity.users.read", "identity.roles.read", "identity.permissions.read", "identity.audit.read", "marketplace.providers.review", "marketplace.media.review", "marketplace.verification.review",
        "marketplace.jobs.moderate",
    ];

    public Task<WorkspaceDescriptor[]> DiscoverAsync(Guid userId, IReadOnlyCollection<string> permissions) =>
        Task.FromResult<WorkspaceDescriptor[]>(permissions.Intersect(AdministrationRead).Any()
            ? [Personal, Administration] : [Personal]);
}

public sealed class WorkspaceDiscovery(AccessPermissions access, IEnumerable<IWorkspaceContributor> contributors)
{
    public async Task<WorkspaceDescriptor[]> AvailableAsync(Guid userId)
    {
        var (_, permissions) = await access.GetAsync(userId);
        var result = new List<WorkspaceDescriptor>();
        foreach (var contributor in contributors) result.AddRange(await contributor.DiscoverAsync(userId, permissions));
        return result.DistinctBy(workspace => workspace.Id).ToArray();
    }
}
