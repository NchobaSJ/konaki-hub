using Konaki.Identity.Application.DTOs;

namespace Konaki.Identity.Infrastructure.Authentication;

public interface IWorkspaceContributor
{
    IEnumerable<WorkspaceDescriptor> Discover(IReadOnlyCollection<string> permissions);
}

public sealed class IdentityWorkspaces : IWorkspaceContributor
{
    public static readonly WorkspaceDescriptor Personal = new("personal", "Personal", "Personal Workspace");
    private static readonly WorkspaceDescriptor Administration = new("administration", "Administration", "Platform Administration");
    private static readonly string[] AdministrationRead = [
        "identity.users.read", "identity.roles.read", "identity.permissions.read", "identity.audit.read",
    ];

    public IEnumerable<WorkspaceDescriptor> Discover(IReadOnlyCollection<string> permissions)
    {
        yield return Personal;
        if (permissions.Intersect(AdministrationRead).Any()) yield return Administration;
    }
}

public sealed class WorkspaceDiscovery(AccessPermissions access, IEnumerable<IWorkspaceContributor> contributors)
{
    public async Task<WorkspaceDescriptor[]> AvailableAsync(Guid userId)
    {
        var (_, permissions) = await access.GetAsync(userId);
        return contributors.SelectMany(contributor => contributor.Discover(permissions))
            .DistinctBy(workspace => workspace.Id).ToArray();
    }
}
