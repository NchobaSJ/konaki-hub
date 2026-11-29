using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Infrastructure.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Konaki.Identity.Tests;

public sealed class IdentityAccessTests
{
    [Fact]
    public void AccessTokenUsesSessionExpiryWhenItIsEarlierAndContainsOnlyIdentityClaims()
    {
        var settings = new TokenOptions
        {
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)),
        };
        var issuer = new TokenIssuer(Options.Create(settings));
        var now = new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc);
        var session = new AccessSession { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), ExpiresAt = now.AddSeconds(90) };

        var (serialized, lifetime) = issuer.Issue(session, now);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(serialized);
        Assert.Equal(90, lifetime);
        Assert.Equal(session.ExpiresAt, jwt.ValidTo);
        Assert.Equal(settings.Issuer, jwt.Issuer);
        Assert.Contains(settings.Audience, jwt.Audiences);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Contains(jwt.Claims, claim => claim.Type == "sub" && claim.Value == session.UserId.ToString());
        Assert.Contains(jwt.Claims, claim => claim.Type == "sid" && claim.Value == session.Id.ToString());
        Assert.DoesNotContain(jwt.Claims, claim => claim.Type is "email" or "role" or "permission");
    }

    [Fact]
    public void RefreshCredentialsAreOpaqueAndHashesAreDeterministic()
    {
        var first = TokenIssuer.NewRefresh();
        var second = TokenIssuer.NewRefresh();
        Assert.Equal(32, WebEncoders.Base64UrlDecode(first).Length);
        Assert.Equal(43, first.Length);
        Assert.NotEqual(first, second);
        Assert.Equal(64, TokenIssuer.Hash(first).Length);
        Assert.Equal(TokenIssuer.Hash(first), TokenIssuer.Hash(first));
        Assert.NotEqual(TokenIssuer.Hash(first), TokenIssuer.Hash(second));
    }

    [Fact]
    public async Task WorkspaceDiscoveryRequiresAdministrativeReadAccess()
    {
        var contributor = new IdentityWorkspaces();
        Assert.Equal(["personal"], (await contributor.DiscoverAsync(Guid.Empty, PermissionCatalogue.Personal)).Select(item => item.Id));
        Assert.Equal(["personal"], (await contributor.DiscoverAsync(Guid.Empty, ["identity.roles.create"])).Select(item => item.Id));
        Assert.Equal(["personal", "administration"], (await contributor.DiscoverAsync(Guid.Empty, ["identity.audit.read"])).Select(item => item.Id));
    }
}
