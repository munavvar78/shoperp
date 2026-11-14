using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Domain.Exceptions;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class ProductAndInventoryEndpointsTests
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
    public async Task CreateProduct_WithInitialStock_ShouldRecordOpeningStockMovement()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var product = new Product
        {
            ShopId = shopId,
            Name = "Everest Garam Masala 100g",
            Barcode = "8901786111018",
            PurchasePrice = 45m,
            SellingPrice = 62m,
            CurrentStock = 50m,
            MinStockAlertLevel = 10m
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        var openingMovement = new StockMovement
        {
            ShopId = shopId,
            ProductId = product.Id,
            MovementType = StockMovementType.AdjustmentUp,
            Quantity = 50m,
            RemainingStockSnapshot = 50m,
            UnitCost = 45m,
            Notes = "Opening stock initialization"
        };
        context.StockMovements.Add(openingMovement);
        await context.SaveChangesAsync();

        // Assert
        var savedProduct = await context.Products.FindAsync(product.Id);
        savedProduct.Should().NotBeNull();
        savedProduct!.CurrentStock.Should().Be(50m);

        var movements = await context.StockMovements.Where(sm => sm.ProductId == product.Id).ToListAsync();
        movements.Should().HaveCount(1);
        movements[0].Quantity.Should().Be(50m);
        movements[0].RemainingStockSnapshot.Should().Be(50m);
    }

    [Fact]
    public async Task DuplicateBarcode_InSameShop_ShouldBeDetected()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        context.Products.Add(new Product
        {
            ShopId = shopId,
            Name = "Parle Hide & Seek",
            Barcode = "8901719101011",
            SellingPrice = 30m,
            IsActive = true
        });
        await context.SaveChangesAsync();

        // Act
        var barcodeExists = await context.Products
            .AnyAsync(p => p.Barcode == "8901719101011" && p.IsActive);

        // Assert
        barcodeExists.Should().BeTrue();
    }

    [Fact]
    public async Task DuplicateBarcode_InDifferentShop_ShouldBeAllowedByTenantFilter()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopA = Guid.NewGuid();
        var shopB = Guid.NewGuid();

        tenantService.SetTenant(shopA);
        context.Products.Add(new Product
        {
            ShopId = shopA,
            Name = "Parle Hide & Seek",
            Barcode = "8901719101011",
            SellingPrice = 30m,
            IsActive = true
        });
        await context.SaveChangesAsync();

        // Switch to Shop B
        tenantService.SetTenant(shopB);

        // Act: Within Shop B, this barcode should NOT exist yet
        var existsInShopB = await context.Products
            .AnyAsync(p => p.Barcode == "8901719101011" && p.IsActive);

        // Assert
        existsInShopB.Should().BeFalse();
    }

    [Fact]
    public async Task ManualStockAdjustment_DamagedGoods_ShouldDeductStockAndRecordLedger()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var product = new Product
        {
            ShopId = shopId,
            Name = "Amul Cow Milk 500ml",
            Barcode = "8901262020019",
            PurchasePrice = 25m,
            SellingPrice = 28m,
            CurrentStock = 30m
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        // Act: Record 3 damaged packets
        decimal damagedQty = 3m;
        product.DeductStock(damagedQty, allowNegativeStock: false);

        var movement = new StockMovement
        {
            ShopId = shopId,
            ProductId = product.Id,
            MovementType = StockMovementType.DamagedGoods,
            Quantity = -damagedQty,
            RemainingStockSnapshot = product.CurrentStock,
            UnitCost = product.PurchasePrice,
            Notes = "Packet leaked during delivery"
        };
        context.StockMovements.Add(movement);
        await context.SaveChangesAsync();

        // Assert
        product.CurrentStock.Should().Be(27m);

        var ledgerEntry = await context.StockMovements
            .FirstOrDefaultAsync(sm => sm.ProductId == product.Id && sm.MovementType == StockMovementType.DamagedGoods);

        ledgerEntry.Should().NotBeNull();
        ledgerEntry!.Quantity.Should().Be(-3m);
        ledgerEntry.RemainingStockSnapshot.Should().Be(27m);
    }
}

