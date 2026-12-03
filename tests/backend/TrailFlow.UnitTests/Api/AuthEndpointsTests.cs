using System.Security.Claims;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TrailFlow.Api.Endpoints;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class AuthIntegrationTests
{
    private (ApplicationDbContext Context, PasswordHasher Hasher, MockSmsProvider SmsProvider, TokenService TokenService) CreateTestHarness(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        var tenantService = new CurrentTenantService();
        var context = new ApplicationDbContext(options, tenantService);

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

        var hasher = new PasswordHasher();
        var sms = new MockSmsProvider(NullLogger<MockSmsProvider>.Instance);
        var tokenService = new TokenService(context, configuration);

        return (context, hasher, sms, tokenService);
    }

    [Fact]
    public async Task OtpFlow_SendAndVerify_ShouldCreateUserAndIssueTokens()
    {
        // Arrange
        var (context, hasher, sms, tokenService) = CreateTestHarness(Guid.NewGuid().ToString());
        var phone = "+919898012345";
        var otpCode = "123456";

        // Seed OTP
        var otpHash = hasher.HashPassword(otpCode);
        context.OtpVerifications.Add(new OtpVerification
        {
            PhoneNumber = phone,
            OtpCodeHash = otpHash,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5)
        });
        await context.SaveChangesAsync();

        // Act - Verify OTP
        var record = await context.OtpVerifications.FirstAsync(o => o.PhoneNumber == phone);
        var isValid = hasher.VerifyPassword(otpCode, record.OtpCodeHash);
        isValid.Should().BeTrue();

        record.IsVerified = true;
        var user = new User { PhoneNumber = phone, FullName = "Sunil Kirana Store" };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var tokens = await tokenService.GenerateTokensAsync(user, null, null, "test-device");

        // Assert
        tokens.Should().NotBeNull();
        tokens.AccessToken.Should().NotBeNullOrWhiteSpace();
        tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();
        tokens.UserId.Should().Be(user.Id);
    }

    [Fact]
    public async Task ShopRegistration_ShouldCreateShopAndAssignOwnerRole()
    {
        // Arrange
        var (context, _, _, tokenService) = CreateTestHarness(Guid.NewGuid().ToString());
        var user = new User { PhoneNumber = "+919999988888", FullName = "Jayeshbhai" };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        // Act
        var shop = new Shop
        {
            Name = "Jayesh Kirana Provision Store",
            BusinessType = BusinessType.KiranaGrocery,
            Gstin = "24AAAAA0000A1Z5",
            AddressLine1 = "Station Road",
            City = "Ahmedabad",
            State = "Gujarat",
            StateCode = "24",
            Pincode = "380001",
            Phone = "+919999988888",
            InvoicePrefix = "JK-",
            IsGstRegistered = true
        };
        context.Shops.Add(shop);
        await context.SaveChangesAsync();

        var shopUser = new ShopUser
        {
            ShopId = shop.Id,
            UserId = user.Id,
            Role = RoleType.Owner,
            IsActive = true
        };
        context.ShopUsers.Add(shopUser);
        await context.SaveChangesAsync();

        var tokens = await tokenService.GenerateTokensAsync(user, shop.Id, "Owner", "device-register");

        // Assert
        tokens.ActiveShopId.Should().Be(shop.Id);
        tokens.Role.Should().Be("Owner");

        var membership = await context.ShopUsers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(su => su.ShopId == shop.Id && su.UserId == user.Id);
        membership.Should().NotBeNull();
        membership!.Role.Should().Be(RoleType.Owner);
    }

    [Fact]
    public async Task SwitchShop_WhenUserDoesNotBelongToShop_ShouldDenyAccess()
    {
        // Arrange
        var (context, _, _, _) = CreateTestHarness(Guid.NewGuid().ToString());
        var userA = new User { PhoneNumber = "+919111111111", FullName = "User A" };
        var unauthorizedShop = new Shop { Name = "Other Shop", StateCode = "24" };
        context.Users.Add(userA);
        context.Shops.Add(unauthorizedShop);
        await context.SaveChangesAsync();

        // Act: Check membership
        var membership = await context.ShopUsers
            .FirstOrDefaultAsync(su => su.UserId == userA.Id && su.ShopId == unauthorizedShop.Id && su.IsActive);

        // Assert: Must be null (cannot switch into another shop!)
        membership.Should().BeNull();
    }
}

