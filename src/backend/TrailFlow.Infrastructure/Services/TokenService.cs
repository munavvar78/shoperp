using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Common;
using TrailFlow.Domain.Entities;

namespace TrailFlow.Infrastructure.Services;

public class TokenService : ITokenService
{
    private readonly IApplicationDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly byte[] _jwtKeyBytes;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _accessTokenExpiryMinutes;
    private readonly int _refreshTokenExpiryDays;

    public TokenService(IApplicationDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;

        var jwtKey = _configuration["Jwt:SecretKey"];
        if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 characters long.");
        }
        _jwtKeyBytes = Encoding.UTF8.GetBytes(jwtKey);
        _issuer = _configuration["Jwt:Issuer"] ?? "TrailFlowRetailApi";
        _audience = _configuration["Jwt:Audience"] ?? "TrailFlowRetailMobile";
        _accessTokenExpiryMinutes = int.TryParse(_configuration["Jwt:AccessTokenExpiryMinutes"], out var mins) ? mins : 15;
        _refreshTokenExpiryDays = int.TryParse(_configuration["Jwt:RefreshTokenExpiryDays"], out var days) ? days : 30;
    }

    public async Task<TokenResponse> GenerateTokensAsync(
        User user,
        Guid? activeShopId,
        string? role,
        string deviceId,
        string? deviceName = null,
        CancellationToken cancellationToken = default)
    {
        var jti = Guid.NewGuid().ToString();
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_accessTokenExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, jti),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.MobilePhone, user.PhoneNumber),
            new(ClaimTypes.Name, user.FullName)
        };

        if (activeShopId.HasValue && activeShopId.Value != Guid.Empty)
        {
            claims.Add(new Claim("shop_id", activeShopId.Value.ToString()));
            claims.Add(new Claim("shopId", activeShopId.Value.ToString()));
        }

        if (!string.IsNullOrEmpty(role))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
            claims.Add(new Claim("role", role));
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAtUtc,
            Issuer = _issuer,
            Audience = _audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(_jwtKeyBytes),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        var accessToken = tokenHandler.WriteToken(token);

        // Generate cryptographically secure refresh token
        var rawRefreshToken = GenerateSecureRandomToken();
        var refreshTokenHash = HashToken(rawRefreshToken);
        var familyId = Guid.NewGuid();

        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            JwtId = jti,
            TokenFamily = familyId,
            DeviceId = deviceId,
            DeviceName = deviceName,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_refreshTokenExpiryDays),
            IsRevoked = false
        };

        _context.RefreshTokens.Add(refreshTokenEntity);
        await _context.SaveChangesAsync(cancellationToken);

        return new TokenResponse(
            accessToken,
            rawRefreshToken,
            expiresAtUtc,
            user.Id,
            activeShopId,
            role);
    }

    public async Task<Result<TokenResponse>> RotateRefreshTokenAsync(
        string rawRefreshToken,
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken) || string.IsNullOrWhiteSpace(deviceId))
            return Result<TokenResponse>.Failure("Refresh token and device identifier are required.");

        var tokenHash = HashToken(rawRefreshToken);

        var existingToken = await _context.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken == null)
            return Result<TokenResponse>.Failure("Invalid refresh token.");

        // BREACH DETECTION: If a revoked token is presented, someone is replaying a stolen token!
        if (existingToken.IsRevoked)
        {
            // Invalidate ALL tokens in this family to protect the user
            var familyTokens = await _context.RefreshTokens
                .Where(rt => rt.TokenFamily == existingToken.TokenFamily && !rt.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var fToken in familyTokens)
            {
                fToken.IsRevoked = true;
                fToken.RevokedAtUtc = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return Result<TokenResponse>.Failure("Security alert: Revoked token presented. Entire session family revoked.");
        }

        if (existingToken.IsExpired)
            return Result<TokenResponse>.Failure("Refresh token has expired. Please log in again.");

        if (existingToken.User == null || !existingToken.User.IsActive)
        {
            existingToken.IsRevoked = true;
            existingToken.RevokedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            return Result<TokenResponse>.Failure("User account is deactivated.");
        }

        if (!string.Equals(existingToken.DeviceId, deviceId.Trim(), StringComparison.Ordinal))
        {
            return Result<TokenResponse>.Failure("Refresh token device mismatch.");
        }

        // Revoke current token
        existingToken.IsRevoked = true;
        existingToken.RevokedAtUtc = DateTime.UtcNow;

        // Determine user active shop & role (IgnoreQueryFilters since refresh has no tenant HTTP context)
        var shopUser = await _context.ShopUsers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(su => su.UserId == existingToken.UserId && su.IsActive, cancellationToken);

        var activeShopId = shopUser?.ShopId;
        var role = shopUser?.Role.ToString();

        // Issue new tokens maintaining the same family
        var jti = Guid.NewGuid().ToString();
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_accessTokenExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, existingToken.UserId.ToString()),
            new(JwtRegisteredClaimNames.Jti, jti),
            new(ClaimTypes.NameIdentifier, existingToken.UserId.ToString()),
            new(ClaimTypes.MobilePhone, existingToken.User?.PhoneNumber ?? string.Empty),
            new(ClaimTypes.Name, existingToken.User?.FullName ?? string.Empty)
        };

        if (activeShopId.HasValue)
        {
            claims.Add(new Claim("shop_id", activeShopId.Value.ToString()));
            claims.Add(new Claim("shopId", activeShopId.Value.ToString()));
        }

        if (!string.IsNullOrEmpty(role))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
            claims.Add(new Claim("role", role));
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAtUtc,
            Issuer = _issuer,
            Audience = _audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(_jwtKeyBytes),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        var newAccessToken = tokenHandler.WriteToken(token);

        var newRawRefreshToken = GenerateSecureRandomToken();
        var newRefreshTokenHash = HashToken(newRawRefreshToken);

        existingToken.ReplacedByTokenHash = newRefreshTokenHash;

        var newRefreshTokenEntity = new RefreshToken
        {
            UserId = existingToken.UserId,
            TokenHash = newRefreshTokenHash,
            JwtId = jti,
            TokenFamily = existingToken.TokenFamily, // Keep family for continuation
            DeviceId = deviceId,
            DeviceName = existingToken.DeviceName,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_refreshTokenExpiryDays),
            IsRevoked = false
        };

        _context.RefreshTokens.Add(newRefreshTokenEntity);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<TokenResponse>.Success(new TokenResponse(
            newAccessToken,
            newRawRefreshToken,
            expiresAtUtc,
            existingToken.UserId,
            activeShopId,
            role));
    }

    public async Task<bool> RevokeTokenFamilyAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            return false;

        var tokenHash = HashToken(rawRefreshToken);
        var token = await _context.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);
        if (token == null)
            return false;

        var familyTokens = await _context.RefreshTokens
            .Where(rt => rt.TokenFamily == token.TokenFamily && !rt.IsRevoked)
            .ToListAsync(cancellationToken);

        foreach (var t in familyTokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static string GenerateSecureRandomToken()
    {
        var bytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = Encoding.UTF8.GetBytes(token);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

