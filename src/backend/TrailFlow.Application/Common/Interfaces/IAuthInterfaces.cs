using TrailFlow.Domain.Common;
using TrailFlow.Domain.Entities;

namespace TrailFlow.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}

public interface ISmsProvider
{
    Task<bool> SendOtpAsync(string phoneNumber, string otpCode, CancellationToken cancellationToken = default);
}

public record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    Guid UserId,
    Guid? ActiveShopId,
    string? Role);

public interface ITokenService
{
    Task<TokenResponse> GenerateTokensAsync(
        User user,
        Guid? activeShopId,
        string? role,
        string deviceId,
        string? deviceName = null,
        CancellationToken cancellationToken = default);

    Task<Result<TokenResponse>> RotateRefreshTokenAsync(
        string rawRefreshToken,
        string deviceId,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeTokenFamilyAsync(string rawRefreshToken, CancellationToken cancellationToken = default);
}

