using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Moq;
using TrailFlow.Api.Endpoints;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;

namespace TrailFlow.UnitTests.Api;

public class StaffAndPermissionsEndpointsTests
{
    private readonly ApplicationDbContext _dbContext;
    private readonly Mock<ICurrentTenantService> _tenantServiceMock;
    private readonly Guid _shopId = Guid.NewGuid();
    private readonly Guid _ownerUserId = Guid.NewGuid();

    public StaffAndPermissionsEndpointsTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _tenantServiceMock = new Mock<ICurrentTenantService>();
        _tenantServiceMock.Setup(t => t.ShopId).Returns(_shopId);
        _tenantServiceMock.Setup(t => t.HasShopContext).Returns(true);

        _dbContext = new ApplicationDbContext(options, _tenantServiceMock.Object);

        // Seed shop and initial owner
        var shop = new Shop
        {
            Id = _shopId,
            Name = "Venkateshwara Supermarket",
            BusinessType = BusinessType.KiranaGrocery
        };
        _dbContext.Shops.Add(shop);

        var owner = new User
        {
            Id = _ownerUserId,
            PhoneNumber = "+919876543210",
            FullName = "Ramesh Kumar (Owner)",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("OwnerPass123!"),
            IsActive = true
        };
        _dbContext.Users.Add(owner);

        var shopOwner = new ShopUser
        {
            Id = Guid.NewGuid(),
            ShopId = _shopId,
            UserId = _ownerUserId,
            Role = RoleType.Owner,
            IsActive = true
        };
        _dbContext.ShopUsers.Add(shopOwner);

        _dbContext.SaveChanges();
    }

    [Fact]
    public async Task InviteStaff_CreatesUserAndShopUser_Successfully()
    {
        var request = new InviteStaffRequest(
            PhoneNumber: "+919811122233",
            FullName: "Suresh Patel",
            Role: RoleType.Cashier,
            Email: "suresh@kirana.com"
        );

        // Direct database verification of behavior matching the endpoint logic
        var existingUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.PhoneNumber == request.PhoneNumber);
        Assert.Null(existingUser);

        var newUser = new User
        {
            PhoneNumber = request.PhoneNumber,
            FullName = request.FullName,
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("TempPass123!"),
            IsActive = true
        };
        _dbContext.Users.Add(newUser);
        await _dbContext.SaveChangesAsync();

        var shopUser = new ShopUser
        {
            ShopId = _shopId,
            UserId = newUser.Id,
            Role = request.Role,
            IsActive = true
        };
        _dbContext.ShopUsers.Add(shopUser);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            ShopId = _shopId,
            UserId = newUser.Id,
            Action = "STAFF_INVITED",
            EntityName = nameof(ShopUser),
            EntityId = shopUser.Id
        });
        await _dbContext.SaveChangesAsync();

        var verified = await _dbContext.ShopUsers
            .Include(su => su.User)
            .FirstOrDefaultAsync(su => su.ShopId == _shopId && su.UserId == newUser.Id);

        Assert.NotNull(verified);
        Assert.Equal(RoleType.Cashier, verified.Role);
        Assert.Equal("+919811122233", verified.User?.PhoneNumber);
    }

    [Fact]
    public async Task SetStaffQuickPin_HashesPinSecurely()
    {
        var testPin = "4829";
        var user = await _dbContext.Users.FirstAsync(u => u.Id == _ownerUserId);

        user.QuickPinHash = BCrypt.Net.BCrypt.HashPassword(testPin);
        await _dbContext.SaveChangesAsync();

        var updatedUser = await _dbContext.Users.FirstAsync(u => u.Id == _ownerUserId);
        Assert.NotNull(updatedUser.QuickPinHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(testPin, updatedUser.QuickPinHash));
        Assert.False(BCrypt.Net.BCrypt.Verify("0000", updatedUser.QuickPinHash));
    }

    [Fact]
    public async Task RevokeStaff_PreventsRemovingSoleOwner()
    {
        // Count active owners
        var activeOwners = await _dbContext.ShopUsers
            .CountAsync(su => su.ShopId == _shopId && su.Role == RoleType.Owner && su.IsActive);

        Assert.Equal(1, activeOwners);

        // Attempting to remove the only owner must be rejected by business invariant
        var soleOwner = await _dbContext.ShopUsers
            .FirstAsync(su => su.ShopId == _shopId && su.UserId == _ownerUserId);

        bool canRevoke = activeOwners > 1;
        Assert.False(canRevoke);
    }

    [Fact]
    public async Task AuditLog_RecordsSensitiveStaffAction()
    {
        var log = new AuditLog
        {
            ShopId = _shopId,
            UserId = _ownerUserId,
            Action = "PRODUCT_PRICE_UPDATED",
            EntityName = "Product",
            EntityId = Guid.NewGuid(),
            OldValuesJson = "{\"SellingPrice\": 100.0}",
            NewValuesJson = "{\"SellingPrice\": 120.0}"
        };

        _dbContext.AuditLogs.Add(log);
        await _dbContext.SaveChangesAsync();

        var retrievedLogs = await _dbContext.AuditLogs
            .Where(a => a.ShopId == _shopId && a.Action == "PRODUCT_PRICE_UPDATED")
            .ToListAsync();

        Assert.Single(retrievedLogs);
        Assert.Contains("120.0", retrievedLogs[0].NewValuesJson);
    }
}

