using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class User : BaseEntity
{
    public string Username { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? AvatarFileId { get; set; }
    /// <summary>Consecutive failed logins (lockout after 5).</summary>
    public int FailedLoginCount { get; set; }
    /// <summary>UTC instant when the lockout ends; null = not locked.</summary>
    public DateTime? LockoutEndAt { get; set; }

    public FileEntry? AvatarFile { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<Property> Properties { get; set; } = new List<Property>();
}
