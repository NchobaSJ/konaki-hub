using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

public sealed class AccountFileCleanup(IServiceScopeFactory scopes, ILogger<AccountFileCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try { await DrainAsync(ct); }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Account file cleanup check failed ({ErrorType}).", error.GetType().Name);
            }
        }
    }

    private async Task DrainAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<KonakiIdentityDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IObjectStorage>();
        var files = await database.Database.SqlQueryRaw<string>("""
            SELECT "ObjectKey" AS "Value" FROM marketplace.account_file_cleanup
            WHERE "RetryAt" <= now() ORDER BY "RetryAt", "ObjectKey" LIMIT 50
            """).ToListAsync(ct);
        foreach (var key in files)
        {
            try
            {
                await storage.RemoveAsync(key, ct);
                await database.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM marketplace.account_file_cleanup WHERE \"ObjectKey\" = {key}", ct);
            }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Account file removal will retry ({ErrorType}).", error.GetType().Name);
                await database.Database.ExecuteSqlInterpolatedAsync(
                    $"""UPDATE marketplace.account_file_cleanup SET "RetryAt" = now() + interval '1 minute' WHERE "ObjectKey" = {key}""", ct);
            }
        }
    }
}
