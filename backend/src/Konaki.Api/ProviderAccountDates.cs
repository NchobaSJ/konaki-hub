using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Application;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

public sealed class ProviderAccountDates(KonakiIdentityDbContext identity) : IProviderAccountDates
{
    public Task<DateTime> CreatedAsync(Guid accountId, CancellationToken ct) =>
        identity.Users.Where(row => row.Id == accountId).Select(row => row.CreatedAt).SingleAsync(ct);
}
