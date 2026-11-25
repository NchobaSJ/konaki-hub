using System.Text.RegularExpressions;
using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Domain.Enums;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace Konaki.Identity.Infrastructure.Authentication;

public sealed class SessionService(KonakiIdentityDbContext database, UserManager<ApplicationUser> users,
    TokenIssuer tokens, IOptions<TokenOptions> options)
{
    private static readonly ApplicationUser DummyUser = new();
    private static readonly PasswordHasher<ApplicationUser> DummyHasher = new();
    private static readonly string DummyHash = DummyHasher.HashPassword(DummyUser, Guid.NewGuid().ToString());

    public static bool Eligible(ApplicationUser user) => user.EmailConfirmed && user.Status == AccountStatus.Active;

    public async Task<IDbContextTransaction> LockAsync(Guid userId)
    {
        var transaction = await database.Database.BeginTransactionAsync();
        try
        {
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 2001))");
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<(TokenResponse? Tokens, AccountError? Error)> LoginAsync(LoginRequest request, string device)
    {
        var email = users.NormalizeEmail(request.Email.Trim());
        var userId = await users.Users.Where(user => user.NormalizedEmail == email)
            .Select(user => (Guid?)user.Id).SingleOrDefaultAsync();
        if (userId is not { } id)
        {
            DummyHasher.VerifyHashedPassword(DummyUser, DummyHash, request.Password);
            Audit("login", "rejected", null);
            await database.SaveChangesAsync();
            return (null, InvalidCredentials);
        }

        await using var transaction = await LockAsync(id);
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
        {
            DummyHasher.VerifyHashedPassword(DummyUser, DummyHash, request.Password);
            return (null, InvalidCredentials);
        }
        var passwordValid = await users.CheckPasswordAsync(user, request.Password);
        var locked = await users.IsLockedOutAsync(user);
        AccountError? failure = null;
        if (!passwordValid)
        {
            if (!locked && user.LockoutEnabled) await users.AccessFailedAsync(user);
            failure = InvalidCredentials;
        }
        else if (locked)
            failure = new("account_locked", "Sign-in is temporarily locked. Try again later.");
        else if (user.Status == AccountStatus.PendingVerification && !user.EmailConfirmed)
            failure = new("verification_required", "Verify your email before signing in.");
        else if (!Eligible(user))
            failure = new("account_unavailable", "This account is unavailable.");

        if (failure is not null)
        {
            Audit("login", "rejected", id);
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            return (null, failure);
        }

        var now = DateTime.UtcNow;
        user.LastLoginAt = now;
        user.AccessFailedCount = 0;
        if (user.LockoutEnd <= now) user.LockoutEnd = null;
        var session = new AccessSession
        {
            Id = Guid.NewGuid(), UserId = id, DeviceName = device,
            SecurityStamp = user.SecurityStamp!, CreatedAt = now, LastUsedAt = now,
            ExpiresAt = now.AddDays(request.RememberMe ? options.Value.RememberDays : options.Value.RefreshDays),
        };
        database.AccessSessions.Add(session);
        var response = Rotate(session, null, now);
        Audit("login", "succeeded", id, session.Id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return (response, null);
    }

    public async Task<TokenResponse?> RefreshAsync(string raw)
    {
        if (!Regex.IsMatch(raw, @"\A[A-Za-z0-9_-]{43}\z")) return null;
        var hash = TokenIssuer.Hash(raw);
        var owner = await (from refresh in database.RefreshCredentials
                           join parentSession in database.AccessSessions on refresh.SessionId equals parentSession.Id
                           where refresh.TokenHash == hash select (Guid?)parentSession.UserId).SingleOrDefaultAsync();
        if (owner is not { } id) return null;
        await using var transaction = await LockAsync(id);
        var token = await database.RefreshCredentials.SingleAsync(row => row.TokenHash == hash);
        var session = await database.AccessSessions.FindAsync(token.SessionId);
        var user = await users.FindByIdAsync(id.ToString());
        var now = DateTime.UtcNow;
        if (session is null || user is null || !Eligible(user) || session.SecurityStamp != user.SecurityStamp
            || session.RevokedAt is not null || session.ExpiresAt <= now || token.ExpiresAt <= now)
            return null;
        if (token.ConsumedAt is not null)
        {
            session.RevokedAt = now;
            session.RevocationReason = "token_reuse";
            Audit("refresh_reuse", "revoked", id, session.Id);
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }

        session.LastUsedAt = now;
        var replacement = Rotate(session, token, now);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return replacement;
    }

    private TokenResponse Rotate(AccessSession session, RefreshCredential? old, DateTime now)
    {
        var raw = TokenIssuer.NewRefresh();
        var replacement = new RefreshCredential
        {
            Id = Guid.NewGuid(), SessionId = session.Id, TokenHash = TokenIssuer.Hash(raw),
            CreatedAt = now, ExpiresAt = session.ExpiresAt,
        };
        database.RefreshCredentials.Add(replacement);
        if (old is not null)
        {
            old.ConsumedAt = now;
            old.ReplacedByTokenId = replacement.Id;
        }
        var (access, seconds) = tokens.Issue(session, now);
        return new(access, raw, "Bearer", seconds, (int)(session.ExpiresAt - now).TotalSeconds);
    }

    public async Task<int> RevokeAsync(Guid owner, Guid? sessionId, string reason)
    {
        var now = DateTime.UtcNow;
        return await database.AccessSessions.Where(session => session.UserId == owner && session.RevokedAt == null
                && (sessionId == null || session.Id == sessionId))
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.RevokedAt, now)
                .SetProperty(item => item.RevocationReason, reason));
    }

    public void Audit(string type, string outcome, Guid? userId, Guid? sessionId = null, Guid? targetId = null) =>
        database.SecurityEvents.Add(new SecurityEvent
        {
            UserId = userId, SessionId = sessionId, TargetId = targetId, EventType = type,
            Outcome = outcome, CreatedAt = DateTime.UtcNow,
        });

    private static readonly AccountError InvalidCredentials = new("invalid_credentials", "The email or password is incorrect.");
}

public sealed record TokenResponse(string AccessToken, string RefreshToken, string TokenType,
    int ExpiresIn, int RefreshExpiresIn);
