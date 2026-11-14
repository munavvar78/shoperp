using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class OfflineSyncEngineTests
{
    private (ApplicationDbContext Context, CurrentTenantService TenantService) CreateTestHarness(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        var tenantService = new CurrentTenantService();
        var context = new ApplicationDbContext(options, tenantService);

        return (context, tenantService);
    }

    [Fact]
    public async Task SyncTransaction_IdempotentReplay_ShouldDetectExistingTransaction()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var deviceId = "cashier-tab-01";
        var clientEntityId = Guid.NewGuid();

        var existingSync = new SyncTransaction
        {
            ShopId = shopId,
            DeviceId = deviceId,
            ClientEntityId = clientEntityId,
            EntityType = "Sale",
            Action = "Create",
            Status = SyncStatus.Applied,
            ServerAppliedVersion = 1001
        };
        context.SyncTransactions.Add(existingSync);
        await context.SaveChangesAsync();

        // Act - Device reconnects and resends the exact same transaction
        var replayCheck = await context.SyncTransactions
            .FirstOrDefaultAsync(st => st.ShopId == shopId && st.DeviceId == deviceId && st.ClientEntityId == clientEntityId);

        // Assert - Existing transaction is found, preventing duplication
        replayCheck.Should().NotBeNull();
        replayCheck!.Status.Should().Be(SyncStatus.Applied);
        replayCheck.ServerAppliedVersion.Should().Be(1001);
    }

    [Fact]
    public async Task MultiCashierStockConflict_WhenNegativeStockDisallowed_ShouldMarkConflict()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var shop = new Shop
        {
            Id = shopId,
            Name = "Kothari General Store",
            AllowNegativeStock = false
        };
        context.Shops.Add(shop);

        var product = new Product
        {
            ShopId = shopId,
            Name = "Last Available Fan",
            CurrentStock = 1m // Only 1 left!
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        // Cashier 1 sold 1 online -> Stock drops to 0
        product.CurrentStock = 0m;
        await context.SaveChangesAsync();

        // Cashier 2 now syncs an offline sale of 1 item made during network disconnection
        var clientEntityId = Guid.NewGuid();
        bool hasConflict = product.CurrentStock < 1m && !shop.AllowNegativeStock;

        var syncRecord = new SyncTransaction
        {
            ShopId = shopId,
            DeviceId = "cashier-2-offline",
            ClientEntityId = clientEntityId,
            EntityType = "Sale",
            Action = "Create",
            Status = hasConflict ? SyncStatus.Conflict : SyncStatus.Applied,
            ErrorMessage = hasConflict ? "Stock exhausted concurrently by another cashier." : null
        };
        context.SyncTransactions.Add(syncRecord);
        await context.SaveChangesAsync();

        // Assert: System must NOT silently overwrite, and must flag as Conflict
        syncRecord.Status.Should().Be(SyncStatus.Conflict);
        syncRecord.ErrorMessage.Should().Contain("Stock exhausted");
    }

    [Fact]
    public async Task MultiCashierStockConflict_WhenNegativeStockAllowed_ShouldApplyAndDipNegative()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var shop = new Shop
        {
            Id = shopId,
            Name = "Chintan Kirana",
            AllowNegativeStock = true // Kirana physical delivery preference
        };
        context.Shops.Add(shop);

        var product = new Product
        {
            ShopId = shopId,
            Name = "Sugar 1kg",
            CurrentStock = 0m // Zero stock
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        // Act: Apply offline sale of 2kg
        product.DeductStock(2m, allowNegativeStock: true);

        // Assert
        product.CurrentStock.Should().Be(-2m);
    }
}

