using TrailFlow.Domain.Common;

namespace TrailFlow.Domain.Entities;

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string TokenHash { get; set; } = string.Empty;
    public string JwtId { get; set; } = string.Empty; // jti
    public Guid TokenFamily { get; set; } // Family UUID for detecting token replay / breach
    public string DeviceId { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAtUtc;
    public bool IsActive => !IsRevoked && !IsExpired;
}

public class OtpVerification : BaseEntity
{
    public string PhoneNumber { get; set; } = string.Empty;
    public string OtpCodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public bool IsVerified { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAtUtc;
}

