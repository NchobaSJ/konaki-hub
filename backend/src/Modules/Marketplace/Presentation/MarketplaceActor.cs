using System.Security.Claims;

namespace Konaki.Marketplace.Presentation;

internal static class MarketplaceActor
{
    public static Guid? AccountId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}
