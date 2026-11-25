
using Microsoft.AspNetCore.Identity;
using Konaki.Identity.Domain.Enums;

namespace Konaki.Identity.Domain.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public AccountStatus Status { get; set; }
        = AccountStatus.PendingVerification;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public DateTime? LastLoginAt { get; set; }
}
