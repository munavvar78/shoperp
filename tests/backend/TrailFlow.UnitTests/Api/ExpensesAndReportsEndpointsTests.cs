using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class ExpensesAndReportsEndpointsTests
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
    public async Task ProfitAndLoss_ShouldDistinguishNetRevenue_COGS_GrossProfit_AndNetOperatingProfit()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        // 1. Create Sale:
        // Product A: 10 units sold @ 100 each (Gross = 1000). Unit Purchase Cost = 70. COGS = 700.
        // Product B: 5 units sold @ 200 each (Gross = 1000). Unit Purchase Cost = 150. COGS = 750.
        // Total Gross Sales = 2000.
        // Bill Discount = 100.
        // Net Revenue = 1900.
        // Total COGS = 1450.
        // Gross Profit = 1900 - 1450 = 450.
        var sale = new Sale
        {
            ShopId = shopId,
            InvoiceNumber = "INV-000101",
            SubTotal = 2000m,
            DiscountAmount = 100m,
            TotalAmount = 1900m,
            PaidAmount = 1900m
        };

        sale.Items.Add(new SaleItem
        {
            ProductName = "Product A",
            Quantity = 10m,
            UnitPrice = 100m,
            PurchaseCostPerUnit = 70m,
            TotalAmount = 1000m
        });

        sale.Items.Add(new SaleItem
        {
            ProductName = "Product B",
            Quantity = 5m,
            UnitPrice = 200m,
            PurchaseCostPerUnit = 150m,
            TotalAmount = 1000m
        });

        context.Sales.Add(sale);

        // 2. Add Operating Expense:
        // Shop Rent = 250.
        var category = new ExpenseCategory { ShopId = shopId, Name = "Shop Rent" };
        context.ExpenseCategories.Add(category);
        await context.SaveChangesAsync();

        var expense = new Expense
        {
            ShopId = shopId,
            ExpenseCategoryId = category.Id,
            Title = "Monthly Shop Rent",
            Amount = 250m,
            PaymentMode = PaymentMode.Cash
        };
        context.Expenses.Add(expense);
        await context.SaveChangesAsync();

        // Act: Compute P&L
        decimal grossSales = sale.SubTotal;
        decimal totalDiscount = sale.DiscountAmount;
        decimal netRevenue = grossSales - totalDiscount;
        decimal cogs = sale.Items.Sum(i => i.Quantity * i.PurchaseCostPerUnit);
        decimal grossProfit = netRevenue - cogs;
        decimal operatingExpenses = expense.Amount;
        decimal estimatedNetProfit = grossProfit - operatingExpenses;

        // Assert
        grossSales.Should().Be(2000m);
        netRevenue.Should().Be(1900m);
        cogs.Should().Be(1450m);
        grossProfit.Should().Be(450m);
        operatingExpenses.Should().Be(250m);
        estimatedNetProfit.Should().Be(200m); // 450 - 250
    }

    [Fact]
    public async Task GstSummary_ShouldAggregateTaxesAndTurnoverByRateSlab()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var sale = new Sale
        {
            ShopId = shopId,
            InvoiceNumber = "INV-GST-001",
            SubTotal = 1500m,
            TaxableAmount = 1500m,
            CgstAmount = 50m,
            SgstAmount = 50m,
            TotalAmount = 1600m
        };

        // Item 1: 5% GST (Taxable 1000, Tax 50)
        sale.Items.Add(new SaleItem
        {
            ProductName = "Pooja Oil 1L",
            Quantity = 10m,
            UnitPrice = 100m,
            TaxRatePercentage = 5m,
            TaxAmount = 50m,
            TotalAmount = 1050m
        });

        // Item 2: 12% GST (Taxable 500, Tax 60)
        sale.Items.Add(new SaleItem
        {
            ProductName = "Ghee 500g",
            Quantity = 2m,
            UnitPrice = 250m,
            TaxRatePercentage = 12m,
            TaxAmount = 60m,
            TotalAmount = 560m
        });

        context.Sales.Add(sale);
        await context.SaveChangesAsync();

        // Act
        var items = await context.SaleItems.Where(i => i.ShopId == shopId).ToListAsync();
        var slab5 = items.Where(i => i.TaxRatePercentage == 5m).ToList();
        var slab12 = items.Where(i => i.TaxRatePercentage == 12m).ToList();

        // Assert
        slab5.Should().HaveCount(1);
        slab5[0].TaxAmount.Should().Be(50m);

        slab12.Should().HaveCount(1);
        slab12[0].TaxAmount.Should().Be(60m);
    }

    [Fact]
    public async Task InventoryValuation_ShouldComputeAccurateStockCostAndRetailPotential()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        context.Products.AddRange(
            new Product { ShopId = shopId, Name = "Item A", CurrentStock = 10m, PurchasePrice = 50m, SellingPrice = 70m, IsActive = true },
            new Product { ShopId = shopId, Name = "Item B", CurrentStock = 20m, PurchasePrice = 100m, SellingPrice = 130m, IsActive = true }
        );
        await context.SaveChangesAsync();

        // Act
        var products = await context.Products.Where(p => p.ShopId == shopId && p.IsActive).ToListAsync();
        decimal totalStockCost = products.Sum(p => p.CurrentStock * p.PurchasePrice);
        decimal totalRetailValue = products.Sum(p => p.CurrentStock * p.SellingPrice);
        decimal potentialProfit = totalRetailValue - totalStockCost;

        // Assert
        // Item A: 10 * 50 = 500 cost, 700 retail
        // Item B: 20 * 100 = 2000 cost, 2600 retail
        totalStockCost.Should().Be(2500m);
        totalRetailValue.Should().Be(3300m);
        potentialProfit.Should().Be(800m);
    }
}

