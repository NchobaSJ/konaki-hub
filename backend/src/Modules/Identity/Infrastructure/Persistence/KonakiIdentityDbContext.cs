
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Konaki.Identity.Domain.Entities;

namespace Konaki.Identity.Infrastructure.Persistence;

public class KonakiIdentityDbContext
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public KonakiIdentityDbContext(
        DbContextOptions<KonakiIdentityDbContext> options)
        : base(options)
    {
    }

    public DbSet<AccessSession> AccessSessions => Set<AccessSession>();
    public DbSet<RefreshCredential> RefreshCredentials => Set<RefreshCredential>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema("identity");

        builder.Entity<AccessSession>(entity =>
        {
            entity.ToTable("refresh_sessions");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(session => session.UserId);
            entity.Property(session => session.DeviceName).HasMaxLength(160);
            entity.Property(session => session.Workspace).HasMaxLength(32);
            entity.Property(session => session.RevocationReason).HasMaxLength(80);
            entity.HasIndex(session => new { session.UserId, session.RevokedAt });
        });
        builder.Entity<RefreshCredential>(entity =>
        {
            entity.ToTable("refresh_tokens");
            entity.HasOne<AccessSession>().WithMany().HasForeignKey(token => token.SessionId);
            entity.Property(token => token.TokenHash).HasMaxLength(64);
            entity.HasIndex(token => token.TokenHash).IsUnique();
        });
        builder.Entity<SecurityEvent>(entity =>
        {
            entity.ToTable("security_events");
            entity.Property(item => item.EventType).HasMaxLength(80);
            entity.Property(item => item.Outcome).HasMaxLength(32);
            entity.HasIndex(item => item.CreatedAt);
            entity.HasIndex(item => new { item.UserId, item.CreatedAt });
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("users");

            entity.Property(u => u.FirstName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(u => u.LastName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(u => u.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.Property(u => u.Email)
                .IsRequired();

            entity.HasIndex(u => u.NormalizedEmail)
                .IsUnique();
        });

        builder.Entity<ApplicationRole>()
            .ToTable("roles")
            .HasData(
                BuiltInRole(1, "User", "Personal account"),
                BuiltInRole(2, "SuperAdmin", "Platform owner"),
                BuiltInRole(3, "PlatformAdmin", "Delegated platform administration"),
                BuiltInRole(4, "SupportAgent", "Account support"),
                BuiltInRole(5, "Auditor", "Read-only security oversight"));

        builder.Entity<IdentityUserRole<Guid>>()
            .ToTable("user_roles");

        builder.Entity<IdentityUserClaim<Guid>>()
            .ToTable("user_claims");

        builder.Entity<IdentityRoleClaim<Guid>>()
            .ToTable("role_claims");

        builder.Entity<IdentityUserLogin<Guid>>()
            .ToTable("user_logins");

        builder.Entity<IdentityUserToken<Guid>>()
            .ToTable("user_tokens");
    }

    private static ApplicationRole BuiltInRole(int number, string name, string description) => new()
    {
        Id = Guid.Parse($"8eed5e06-97a2-43ec-a158-ae4ac9f56e{number:00}"),
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        Description = description,
        ConcurrencyStamp = $"konaki-built-in-{number}",
        CreatedAt = new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc),
    };
}
