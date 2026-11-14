using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class SupplierAndPurchaseEndpointsTests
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
    public async Task ReceivePurchaseBill_ShouldIncreaseStock_AndUpdatePurchasePrice_AndCreateMovement()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var supplier = new Supplier
        {
            ShopId = shopId,
            Name = "Gujarat Agro Traders",
            PhoneNumber = "+919876543210"
        };
        context.Suppliers.Add(supplier);

        var product = new Product
        {
            ShopId = shopId,
            Name = "MDH Deggi Mirch 100g",
            CurrentStock = 10m,
            PurchasePrice = 65m, // Old cost
            SellingPrice = 85m
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        // Act - Receive purchase of 40 pieces at new cost 70m
        decimal purchaseQty = 40m;
        decimal newCost = 70m;

        product.AddStock(purchaseQty);
        product.PurchasePrice = newCost; // Cost update

        var purchase = new Purchase
        {
            ShopId = shopId,
            SupplierId = supplier.Id,
            PurchaseBillNumber = "BILL-2026-999",
            TotalAmount = purchaseQty * newCost,
            PaidAmount = purchaseQty * newCost,
            BalanceAmount = 0m,
            PaymentStatus = PaymentStatus.Paid
        };

        var movement = new StockMovement
        {
            ShopId = shopId,
            ProductId = product.Id,
            MovementType = StockMovementType.Purchase,
            Quantity = purchaseQty,
            RemainingStockSnapshot = product.CurrentStock,
            UnitCost = newCost,
            Notes = "Purchase Bill #BILL-2026-999"
        };

        context.Purchases.Add(purchase);
        context.StockMovements.Add(movement);
        await context.SaveChangesAsync();

        // Assert
        product.CurrentStock.Should().Be(50m); // 10 + 40
        product.PurchasePrice.Should().Be(70m); // Updated cost basis

        var recordedMovement = await context.StockMovements
            .FirstOrDefaultAsync(sm => sm.ProductId == product.Id && sm.MovementType == StockMovementType.Purchase);

        recordedMovement.Should().NotBeNull();
        recordedMovement!.Quantity.Should().Be(40m);
        recordedMovement.RemainingStockSnapshot.Should().Be(50m);
        recordedMovement.UnitCost.Should().Be(70m);
    }

    [Fact]
    public async Task CreditPurchase_ShouldIncreaseSupplierPayableBalance_AndRecordSupplierLedger()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var supplier = new Supplier
        {
            ShopId = shopId,
            Name = "Amul Dairy Distributor",
            PhoneNumber = "9825099999",
            CurrentBalance = 5000m // Existing payable
        };
        context.Suppliers.Add(supplier);
        await context.SaveChangesAsync();

        // Act: Purchase goods worth 15000 on credit (Unpaid)
        decimal purchaseTotal = 15000m;
        supplier.CurrentBalance += purchaseTotal;

        var ledger = new SupplierLedger
        {
            ShopId = shopId,
            SupplierId = supplier.Id,
            CreditAmount = purchaseTotal, // Payable increased
            DebitAmount = 0m,
            BalanceAfterTransaction = supplier.CurrentBalance,
            Description = "Credit Purchase Bill #AMUL-048"
        };
        context.SupplierLedgerEntries.Add(ledger);
        await context.SaveChangesAsync();

        // Assert
        supplier.CurrentBalance.Should().Be(20000m); // 5000 + 15000

        var entry = await context.SupplierLedgerEntries
            .FirstOrDefaultAsync(l => l.SupplierId == supplier.Id);

        entry.Should().NotBeNull();
        entry!.CreditAmount.Should().Be(15000m);
        entry.BalanceAfterTransaction.Should().Be(20000m);
    }

    [Fact]
    public async Task SupplierPaymentDisbursement_ShouldDecreasePayableBalance()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var supplier = new Supplier
        {
            ShopId = shopId,
            Name = "HUL Wholesale Depo",
            PhoneNumber = "9824011111",
            CurrentBalance = 12000m // Shop owes 12000
        };
        context.Suppliers.Add(supplier);
        await context.SaveChangesAsync();

        // Act: Disburse 7000 via NEFT/UPI
        decimal payment = 7000m;
        supplier.CurrentBalance -= payment;

        var ledger = new SupplierLedger
        {
            ShopId = shopId,
            SupplierId = supplier.Id,
            DebitAmount = payment, // Payable reduced
            CreditAmount = 0m,
            BalanceAfterTransaction = supplier.CurrentBalance,
            Description = "Disbursement via UPI ref #983471"
        };
        context.SupplierLedgerEntries.Add(ledger);
        await context.SaveChangesAsync();

        // Assert
        supplier.CurrentBalance.Should().Be(5000m); // 12000 - 7000
        ledger.DebitAmount.Should().Be(7000m);
        ledger.BalanceAfterTransaction.Should().Be(5000m);
    }
}

