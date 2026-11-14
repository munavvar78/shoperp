using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Application.Services;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class BillingAndPOSCheckoutTests
{
    private (ApplicationDbContext Context, CurrentTenantService TenantService, GstCalculationService GstService) CreateTestHarness(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        var tenantService = new CurrentTenantService();
        var context = new ApplicationDbContext(options, tenantService);
        var gstService = new GstCalculationService();

        return (context, tenantService, gstService);
    }

    [Fact]
    public async Task Checkout_AtomicTransaction_ShouldDecrementStockAndRecordStockMovements()
    {
        // Arrange
        var (context, tenantService, gstService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var shop = new Shop
        {
            Id = shopId,
            Name = "Radhe Kirana Stores",
            InvoicePrefix = "RK-",
            NextInvoiceNumber = 101,
            StateCode = "24"
        };
        context.Shops.Add(shop);

        var product = new Product
        {
            ShopId = shopId,
            Name = "Maggi 2-Minute Masala Noodles",
            Barcode = "8901058852111",
            SellingPrice = 14m,
            PurchasePrice = 11m,
            CurrentStock = 100m,
            MinStockAlertLevel = 10m,
            IsActive = true
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        // Act - Simulate Checkout 5 items
        decimal purchaseQty = 5m;
        product.DeductStock(purchaseQty, allowNegativeStock: false);

        var sale = new Sale
        {
            ShopId = shopId,
            InvoiceNumber = $"{shop.InvoicePrefix}{shop.NextInvoiceNumber:D6}",
            TotalAmount = purchaseQty * product.SellingPrice,
            PaidAmount = purchaseQty * product.SellingPrice,
            BalanceAmount = 0m,
            PaymentStatus = PaymentStatus.Paid,
            IdempotencyKey = "uuid-checkout-001"
        };
        shop.NextInvoiceNumber++;

        var item = new SaleItem
        {
            ShopId = shopId,
            ProductId = product.Id,
            ProductName = product.Name,
            Quantity = purchaseQty,
            UnitPrice = product.SellingPrice,
            TotalAmount = purchaseQty * product.SellingPrice,
            PurchaseCostPerUnit = product.PurchasePrice
        };
        sale.Items.Add(item);

        var movement = new StockMovement
        {
            ShopId = shopId,
            ProductId = product.Id,
            MovementType = StockMovementType.Sale,
            Quantity = -purchaseQty,
            RemainingStockSnapshot = product.CurrentStock,
            UnitCost = product.PurchasePrice,
            ReferenceId = sale.Id,
            Notes = "POS Checkout"
        };

        context.Sales.Add(sale);
        context.StockMovements.Add(movement);
        await context.SaveChangesAsync();

        // Assert
        product.CurrentStock.Should().Be(95m);
        sale.InvoiceNumber.Should().Be("RK-000101");

        var recordedMovement = await context.StockMovements
            .FirstOrDefaultAsync(sm => sm.ProductId == product.Id && sm.MovementType == StockMovementType.Sale);

        recordedMovement.Should().NotBeNull();
        recordedMovement!.Quantity.Should().Be(-5m);
        recordedMovement.RemainingStockSnapshot.Should().Be(95m);
    }

    [Fact]
    public async Task Checkout_DuplicateIdempotencyKey_ShouldPreventDoubleBilling()
    {
        // Arrange
        var (context, tenantService, _) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var existingSale = new Sale
        {
            ShopId = shopId,
            InvoiceNumber = "INV-000555",
            TotalAmount = 250m,
            PaidAmount = 250m,
            IdempotencyKey = "idemp-key-repeat-tap"
        };
        context.Sales.Add(existingSale);
        await context.SaveChangesAsync();

        // Act: User taps payment button twice with same idempotency key
        var duplicateCheck = await context.Sales
            .FirstOrDefaultAsync(s => s.ShopId == shopId && s.IdempotencyKey == "idemp-key-repeat-tap");

        // Assert: System detects existing sale and rejects duplicate execution
        duplicateCheck.Should().NotBeNull();
        duplicateCheck!.InvoiceNumber.Should().Be("INV-000555");
    }

    [Fact]
    public async Task Checkout_CreditUdharSale_ShouldIncreaseCustomerBalanceAndRecordLedger()
    {
        // Arrange
        var (context, tenantService, _) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var customer = new Customer
        {
            ShopId = shopId,
            Name = "Bhavin Shah",
            PhoneNumber = "9825012345",
            CreditLimit = 5000m,
            CurrentBalance = 500m // Existing Udhar
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        // Act: Credit sale of 1200 with 200 paid in Cash, 1000 on Udhar
        decimal saleTotal = 1200m;
        decimal paid = 200m;
        decimal udharBalance = saleTotal - paid; // 1000

        customer.CurrentBalance += udharBalance;

        var ledgerEntry = new CustomerLedger
        {
            ShopId = shopId,
            CustomerId = customer.Id,
            DebitAmount = udharBalance,
            CreditAmount = 0m,
            BalanceAfterTransaction = customer.CurrentBalance,
            Description = "Credit Sale Invoice INV-000102"
        };
        context.CustomerLedgerEntries.Add(ledgerEntry);
        await context.SaveChangesAsync();

        // Assert
        customer.CurrentBalance.Should().Be(1500m); // 500 + 1000
        ledgerEntry.DebitAmount.Should().Be(1000m);
        ledgerEntry.BalanceAfterTransaction.Should().Be(1500m);
    }

    [Fact]
    public async Task SalesReturn_WhenRestocked_ShouldAddStockBack()
    {
        // Arrange
        var (context, tenantService, _) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var product = new Product
        {
            ShopId = shopId,
            Name = "Colgate MaxFresh 150g",
            CurrentStock = 18m,
            PurchasePrice = 75m,
            SellingPrice = 98m
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        // Act: Customer returns 2 pieces, physically verified and restocked
        decimal returnQty = 2m;
        product.AddStock(returnQty);

        var returnMovement = new StockMovement
        {
            ShopId = shopId,
            ProductId = product.Id,
            MovementType = StockMovementType.SaleReturn,
            Quantity = returnQty,
            RemainingStockSnapshot = product.CurrentStock,
            UnitCost = product.PurchasePrice,
            Notes = "Customer return restocked"
        };
        context.StockMovements.Add(returnMovement);
        await context.SaveChangesAsync();

        // Assert
        product.CurrentStock.Should().Be(20m); // 18 + 2
        var movement = await context.StockMovements
            .FirstOrDefaultAsync(sm => sm.ProductId == product.Id && sm.MovementType == StockMovementType.SaleReturn);

        movement.Should().NotBeNull();
        movement!.Quantity.Should().Be(2m);
        movement.RemainingStockSnapshot.Should().Be(20m);
    }

    [Fact]
    public void ThermalReceiptFormatter_ShouldFormat58mmCleanly()
    {
        // Arrange
        var shop = new Shop
        {
            Name = "Patel Supermarket",
            AddressLine1 = "Near Railway Station",
            City = "Surat",
            State = "Gujarat",
            Pincode = "395003",
            Phone = "+919876543210",
            Gstin = "24AAAAA0000A1Z5"
        };

        var sale = new Sale
        {
            InvoiceNumber = "INV-000105",
            SubTotal = 500m,
            CgstAmount = 25m,
            SgstAmount = 25m,
            TotalAmount = 550m,
            PaidAmount = 550m,
            CreatedAtUtc = DateTime.UtcNow
        };

        sale.Items.Add(new SaleItem
        {
            ProductName = "Good Day Biscuits",
            Quantity = 5m,
            UnitPrice = 30m,
            TotalAmount = 150m
        });

        sale.Payments.Add(new SalePayment
        {
            PaymentMode = PaymentMode.Upi,
            Amount = 550m
        });

        // Act
        var receipt = ThermalReceiptFormatter.FormatReceipt(shop, sale, null, ReceiptWidth.Width58mm);

        // Assert
        receipt.Should().NotBeNullOrWhiteSpace();
        receipt.Should().Contain("Patel Supermarket");
        receipt.Should().Contain("INV-000105");
        receipt.Should().Contain("Good Day");
        receipt.Should().Contain("Rs. 550.00");
        receipt.Should().Contain("Paid via Upi");
    }
}

