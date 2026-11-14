using System.Security.Claims;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Infrastructure;

public class TokenServiceTests
{
    private (ApplicationDbContext Context, TokenService Service) CreateSut(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        var context = new ApplicationDbContext(options, new CurrentTenantService());

        var inMemorySettings = new Dictionary<string, string?>
        {
            {"Jwt:SecretKey", "Test_Secret_Key_For_Automated_Unit_Tests_32_Chars_Min!"},
            {"Jwt:Issuer", "TrailFlowTestIssuer"},
            {"Jwt:Audience", "TrailFlowTestAudience"},
            {"Jwt:AccessTokenExpiryMinutes", "15"},
            {"Jwt:RefreshTokenExpiryDays", "30"}
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var service = new TokenService(context, configuration);
        return (context, service);
    }

    [Fact]
    public async Task GenerateTokensAsync_ShouldProduceValidTokensAndPersistFamily()
    {
        // Arrange
        var (context, sut) = CreateSut(Guid.NewGuid().ToString());
        var user = new User
        {
            PhoneNumber = "+919876543210",
            FullName = "Ramesh Patel"
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var shopId = Guid.NewGuid();

        // Act
        var response = await sut.GenerateTokensAsync(
            user,
            activeShopId: shopId,
            role: "Owner",
            deviceId: "device-test-01");

        // Assert
        response.AccessToken.Should().NotBeNullOrWhiteSpace();
        response.RefreshToken.Should().NotBeNullOrWhiteSpace();
        response.UserId.Should().Be(user.Id);
        response.ActiveShopId.Should().Be(shopId);
        response.Role.Should().Be("Owner");

        var storedTokens = await context.RefreshTokens.ToListAsync();
        storedTokens.Should().HaveCount(1);
        storedTokens[0].UserId.Should().Be(user.Id);
        storedTokens[0].IsRevoked.Should().BeFalse();
        storedTokens[0].DeviceId.Should().Be("device-test-01");
    }

    [Fact]
    public async Task RotateRefreshTokenAsync_WhenValidToken_ShouldRotateTokenAndPreserveFamily()
    {
        // Arrange
        var (context, sut) = CreateSut(Guid.NewGuid().ToString());
        var user = new User
        {
            PhoneNumber = "+919876543210",
            FullName = "Ramesh Patel"
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var initialTokens = await sut.GenerateTokensAsync(user, Guid.NewGuid(), "Cashier", "device-test-01");

        // Act
        var rotateResult = await sut.RotateRefreshTokenAsync(initialTokens.RefreshToken, "device-test-01");

        // Assert
        rotateResult.IsSuccess.Should().BeTrue();
        rotateResult.Value.RefreshToken.Should().NotBe(initialTokens.RefreshToken);

        var tokens = await context.RefreshTokens.ToListAsync();
        tokens.Should().HaveCount(2);

        var oldToken = tokens.First(t => t.IsRevoked);
        var newToken = tokens.First(t => !t.IsRevoked);

        oldToken.TokenFamily.Should().Be(newToken.TokenFamily);
        oldToken.ReplacedByTokenHash.Should().NotBeNull();
    }

    [Fact]
    public async Task RotateRefreshTokenAsync_WhenRevokedTokenReplayed_ShouldTriggerBreachDetectionAndRevokeEntireFamily()
    {
        // Arrange
        var (context, sut) = CreateSut(Guid.NewGuid().ToString());
        var user = new User
        {
            PhoneNumber = "+919876543210",
            FullName = "Ramesh Patel"
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        // 1. Initial generation
        var initial = await sut.GenerateTokensAsync(user, Guid.NewGuid(), "Owner", "device-test-01");

        // 2. Legitimate rotation (old token is now revoked)
        var firstRotation = await sut.RotateRefreshTokenAsync(initial.RefreshToken, "device-test-01");
        firstRotation.IsSuccess.Should().BeTrue();

        // 3. Attack scenario: Adversary attempts to use the old initial.RefreshToken again!
        var attackResult = await sut.RotateRefreshTokenAsync(initial.RefreshToken, "attacker-device");

        // Assert
        attackResult.IsFailure.Should().BeTrue();
        attackResult.Error.Should().Contain("Security alert");

        // All tokens in that family must now be revoked
        var tokens = await context.RefreshTokens.ToListAsync();
        tokens.Should().OnlyContain(t => t.IsRevoked);
    }
}

public class PasswordHasherTests
{
    private readonly PasswordHasher _sut = new();

    [Fact]
    public void HashPassword_And_VerifyPassword_ShouldVerifyCorrectly()
    {
        // Arrange
        var password = "SecureRetailPassword#2026";

        // Act
        var hash = _sut.HashPassword(password);
        var isValid = _sut.VerifyPassword(password, hash);
        var isInvalid = _sut.VerifyPassword("WrongPassword", hash);

        // Assert
        hash.Should().NotBeNullOrWhiteSpace();
        hash.Should().NotBe(password);
        isValid.Should().BeTrue();
        isInvalid.Should().BeFalse();
    }
}

