using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Konaki.Identity.Domain.Entities;

namespace Konaki.Identity.Infrastructure.Authentication;

public sealed class TokenOptions
{
    public string Issuer { get; init; } = "Konaki";
    public string Audience { get; init; } = "Konaki.Api";
    public string SigningKey { get; init; } = "";
    public int AccessMinutes { get; init; } = 15;
    public int RefreshDays { get; init; } = 7;
    public int RememberDays { get; init; } = 30;
}

public sealed class TokenIssuer(IOptions<TokenOptions> options)
{
    public static byte[] KeyBytes(string value)
    {
        var bytes = new byte[64];
        return Convert.TryFromBase64String(value, bytes, out var count) ? bytes[..count] : [];
    }

    public (string Token, int Seconds) Issue(AccessSession session, DateTime now)
    {
        var settings = options.Value;
        var expires = new[] { now.AddMinutes(settings.AccessMinutes), session.ExpiresAt }.Min();
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [
                new("sub", session.UserId.ToString()),
                new("sid", session.Id.ToString()),
                new("jti", Guid.NewGuid().ToString()),
                new("iat", EpochTime.GetIntDate(now).ToString(), ClaimValueTypes.Integer64),
            ],
            now, expires, new SigningCredentials(
                new SymmetricSecurityKey(KeyBytes(settings.SigningKey)), SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), Math.Max(0, (int)(expires - now).TotalSeconds));
    }

    public static string NewRefresh() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
}
