namespace Konaki.Identity.Infrastructure.Authentication;

public interface IAccountContentDeletion
{
    Task DeleteAsync(Guid[] userIds, CancellationToken cancellation);
}
