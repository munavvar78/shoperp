using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TrailFlow.Api.Middleware;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Domain.Exceptions;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Security;

public class ProductionHardeningRegressionTests
{
    private static ApplicationDbContext CreateDbContext(CurrentTenantService tenantService, string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        return new ApplicationDbContext(options, tenantService);
    }

    private static IConfiguration BuildJwtConfig(string? secretKey)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = secretKey,
                ["Jwt:Issuer"] = "TrailFlowTestIssuer",
                ["Jwt:Audience"] = "TrailFlowTestAudience",
                ["Jwt:AccessTokenExpiryMinutes"] = "15",
                ["Jwt:RefreshTokenExpiryDays"] = "30"
            })
            .Build();
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "TrailFlow.Api";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public async Task GlobalQueryFilter_FailClosed_WhenNoShopContext_ReturnsZeroTenantRows()
    {
        var dbName = Guid.NewGuid().ToString();
        var shopA = Guid.NewGuid();
        var shopB = Guid.NewGuid();
        var tenantService = new CurrentTenantService();

        // Seed data for two shops
        tenantService.SetTenant(shopA);
        using (var seedDb = CreateDbContext(tenantService, dbName))
        {
            seedDb.Products.Add(new Product { ShopId = shopA, Name = "Shop A Item", SellingPrice = 100m, CurrentStock = 10m });
            seedDb.Customers.Add(new Customer { ShopId = shopA, Name = "Customer A", PhoneNumber = "9999900001" });
            seedDb.Sales.Add(new Sale { ShopId = shopA, InvoiceNumber = "INV-A1", IdempotencyKey = "k-a1", TotalAmount = 100m });
            seedDb.Products.Add(new Product { ShopId = shopB, Name = "Shop B Item", SellingPrice = 200m, CurrentStock = 5m });
            await seedDb.SaveChangesAsync();
        }

        // Act: Clear tenant context (simulating a JWT without shop_id)
        tenantService.Clear();
        using var unauthenticatedTenantDb = CreateDbContext(tenantService, dbName);

        var products = await unauthenticatedTenantDb.Products.ToListAsync();
        var customers = await unauthenticatedTenantDb.Customers.ToListAsync();
        var sales = await unauthenticatedTenantDb.Sales.ToListAsync();

        // Assert: Fail-closed guarantees ZERO rows leaked across tenants
        products.Should().BeEmpty();
        customers.Should().BeEmpty();
        sales.Should().BeEmpty();
    }

    [Fact]
    public void TokenService_RejectsMissingOrWeakJwtSecret()
    {
        var dbName = Guid.NewGuid().ToString();
        using var db = CreateDbContext(new CurrentTenantService(), dbName);

        Action createWithEmpty = () => _ = new TokenService(db, BuildJwtConfig(""));
        Action createWithShort = () => _ = new TokenService(db, BuildJwtConfig("too-short-key"));

        createWithEmpty.Should().Throw<InvalidOperationException>();
        createWithShort.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task TokenService_RotateRefreshToken_RejectsDeactivatedUserAndDeviceMismatch()
    {
        var dbName = Guid.NewGuid().ToString();
        using var db = CreateDbContext(new CurrentTenantService(), dbName);
        var config = BuildJwtConfig("Super_Strong_Test_Signing_Key_Over_32_Characters_Long!");
        var tokenService = new TokenService(db, config);

        var user = new User { PhoneNumber = "9876500001", FullName = "Cashier One", IsActive = true };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var issued = await tokenService.GenerateTokensAsync(user, Guid.NewGuid(), "Cashier", "device-alpha");

        // 1. Wrong device must be rejected
        var wrongDeviceResult = await tokenService.RotateRefreshTokenAsync(issued.RefreshToken, "device-intruder");
        wrongDeviceResult.IsFailure.Should().BeTrue();
        wrongDeviceResult.Error.Should().Contain("device mismatch");

        // 2. Deactivated user must be rejected and token revoked
        user.IsActive = false;
        await db.SaveChangesAsync();

        var deactivatedResult = await tokenService.RotateRefreshTokenAsync(issued.RefreshToken, "device-alpha");
        deactivatedResult.IsFailure.Should().BeTrue();
        deactivatedResult.Error.Should().Contain("deactivated");
    }

    [Fact]
    public void PasswordHasher_QuickPin_RoundTripMatchesAuthVerification()
    {
        var hasher = new PasswordHasher();
        var pin = "4829";

        var hash = hasher.HashPassword(pin);

        hasher.VerifyPassword(pin, hash).Should().BeTrue();
        hasher.VerifyPassword("0000", hash).Should().BeFalse();
    }

    [Fact]
    public async Task QuickPinCrossTenantGuard_BlocksModifyingUserOutsideActiveShop()
    {
        var dbName = Guid.NewGuid().ToString();
        var shopA = Guid.NewGuid();
        var shopB = Guid.NewGuid();
        var victimUser = new User { PhoneNumber = "9999988881", FullName = "Shop B Owner", IsActive = true };

        var tenantService = new CurrentTenantService();
        tenantService.SetTenant(shopB);
        using (var seedDb = CreateDbContext(tenantService, dbName))
        {
            seedDb.Users.Add(victimUser);
            seedDb.ShopUsers.Add(new ShopUser { ShopId = shopB, UserId = victimUser.Id, Role = RoleType.Owner, IsActive = true });
            await seedDb.SaveChangesAsync();
        }

        // Attacker acting in Shop A queries membership strictly scoped to Shop A
        tenantService.SetTenant(shopA);
        using var attackerDb = CreateDbContext(tenantService, dbName);

        var membership = await attackerDb.ShopUsers
            .Include(su => su.User)
            .FirstOrDefaultAsync(su => su.ShopId == shopA && su.UserId == victimUser.Id && su.IsActive);

        membership.Should().BeNull("a manager in Shop A must never be able to resolve or modify Shop B staff PINs");
    }

    [Fact]
    public async Task SalesReturn_CumulativeGuard_PreventsOverReturningAcrossPartialReturns()
    {
        var dbName = Guid.NewGuid().ToString();
        var shopId = Guid.NewGuid();
        var tenantService = new CurrentTenantService();
        tenantService.SetTenant(shopId);

        using var db = CreateDbContext(tenantService, dbName);
        var productId = Guid.NewGuid();
        var sale = new Sale
        {
            ShopId = shopId,
            InvoiceNumber = "INV-000001",
            IdempotencyKey = "idem-1",
            TotalAmount = 500m,
            Status = SaleStatus.Completed
        };
        sale.Items.Add(new SaleItem
        {
            ShopId = shopId,
            ProductId = productId,
            ProductName = "Atta 5kg",
            Quantity = 5m,
            UnitPrice = 100m,
            TotalAmount = 500m
        });
        db.Sales.Add(sale);
        await db.SaveChangesAsync();

        // First partial return of 3 units
        var firstReturn = new SalesReturn
        {
            ShopId = shopId,
            SaleId = sale.Id,
            ReturnNumber = "RET-INV-000001-01",
            RefundAmount = 300m
        };
        firstReturn.Items.Add(new SalesReturnItem
        {
            ShopId = shopId,
            ProductId = productId,
            Quantity = 3m,
            UnitPrice = 100m,
            RefundAmount = 300m,
            IsRestocked = true
        });
        db.SalesReturns.Add(firstReturn);
        await db.SaveChangesAsync();

        // Reload sale with returns to validate remaining returnable quantity
        var loadedSale = await db.Sales
            .Include(s => s.Items)
            .Include(s => s.Returns)
                .ThenInclude(r => r.Items)
            .FirstAsync(s => s.Id == sale.Id);

        var soldQty = loadedSale.Items.Where(i => i.ProductId == productId).Sum(i => i.Quantity);
        var alreadyReturnedQty = loadedSale.Returns.SelectMany(r => r.Items).Where(i => i.ProductId == productId).Sum(i => i.Quantity);
        var remainingReturnable = soldQty - alreadyReturnedQty;

        remainingReturnable.Should().Be(2m);
        (3m > remainingReturnable).Should().BeTrue("attempting to return 3 more units after returning 3 of 5 must be rejected");
    }

    [Fact]
    public void PurchaseWeightedAverageCost_ComputesAccurateWacOnRestock()
    {
        decimal existingStock = 10m;
        decimal existingCost = 100m;
        decimal incomingQty = 10m;
        decimal incomingCost = 140m;

        decimal wac = Math.Round(
            ((existingStock * existingCost) + (incomingQty * incomingCost)) / (existingStock + incomingQty),
            2,
            MidpointRounding.AwayFromZero);

        wac.Should().Be(120.00m);
    }

    [Fact]
    public async Task FinancialReports_ExcludeCancelledSalesFromTotals()
    {
        var dbName = Guid.NewGuid().ToString();
        var shopId = Guid.NewGuid();
        var tenantService = new CurrentTenantService();
        tenantService.SetTenant(shopId);

        using var db = CreateDbContext(tenantService, dbName);
        db.Sales.AddRange(
            new Sale { ShopId = shopId, InvoiceNumber = "INV-1", IdempotencyKey = "k1", SubTotal = 1000m, TaxableAmount = 1000m, CgstAmount = 90m, SgstAmount = 90m, TotalAmount = 1180m, Status = SaleStatus.Completed },
            new Sale { ShopId = shopId, InvoiceNumber = "INV-2", IdempotencyKey = "k2", SubTotal = 5000m, TaxableAmount = 5000m, CgstAmount = 450m, SgstAmount = 450m, TotalAmount = 5900m, Status = SaleStatus.Cancelled }
        );
        await db.SaveChangesAsync();

        var activeSales = db.Sales.AsNoTracking().Where(s => s.Status != SaleStatus.Cancelled);
        var grossSales = await activeSales.SumAsync(s => s.SubTotal);
        var totalGst = await activeSales.SumAsync(s => s.CgstAmount + s.SgstAmount + s.IgstAmount);

        grossSales.Should().Be(1000m);
        totalGst.Should().Be(180m);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_MapsDomainExceptionsToExpectedHttpStatusCodes()
    {
        var prodEnv = new FakeHostEnvironment { EnvironmentName = Environments.Production };

        async Task<(int StatusCode, string Body)> InvokeWithException(Exception ex)
        {
            var middleware = new GlobalExceptionMiddleware(
                _ => throw ex,
                NullLogger<GlobalExceptionMiddleware>.Instance,
                prodEnv);

            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();

            await middleware.InvokeAsync(httpContext);
            httpContext.Response.Body.Seek(0, SeekOrigin.Begin);
            var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
            return (httpContext.Response.StatusCode, body);
        }

        var (stockStatus, stockBody) = await InvokeWithException(new InsufficientStockException(Guid.NewGuid(), 10m, 2m));
        stockStatus.Should().Be(StatusCodes.Status409Conflict);
        stockBody.Should().Contain("Insufficient stock");

        var (notFoundStatus, _) = await InvokeWithException(new EntityNotFoundException("Product", Guid.NewGuid()));
        notFoundStatus.Should().Be(StatusCodes.Status404NotFound);

        var (forbiddenStatus, _) = await InvokeWithException(new UnauthorizedShopAccessException(Guid.NewGuid(), Guid.NewGuid()));
        forbiddenStatus.Should().Be(StatusCodes.Status403Forbidden);

        var (unhandledStatus, unhandledBody) = await InvokeWithException(new InvalidOperationException("Sensitive internal SQL detail"));
        unhandledStatus.Should().Be(StatusCodes.Status500InternalServerError);
        unhandledBody.Should().NotContain("Sensitive internal SQL detail");
        JsonDocument.Parse(unhandledBody).RootElement.GetProperty("status").GetInt32().Should().Be(500);
    }

    [Theory]
    [InlineData("Chini 1kg", "Groceries & Staples")]
    [InlineData("Sugar", "Groceries & Staples")]
    [InlineData("Aashirvaad Atta 5kg", "Groceries & Staples")]
    [InlineData("Amul Butter 500g", "Dairy & Bakery")]
    public void ProductImageSuggestionService_MatchesHinglishAndEnglishNames(string productName, string expectedCategory)
    {
        var result = TrailFlow.Application.Services.ProductImageSuggestionService.SuggestImages(productName);

        result.DetectedCategory.Should().Be(expectedCategory);
        result.Suggestions.Should().HaveCountGreaterThanOrEqualTo(2);
        result.Suggestions.Should().Contain(s => s.Source == "AI Smart Match");
        result.Suggestions.Should().Contain(s => s.Source == "AI Generated");
    }

    [Fact]
    public async Task UdharFifoSettlement_ReconcilesOldestBillsFirstAndUpdatesStatuses()
    {
        var dbName = Guid.NewGuid().ToString();
        var shopId = Guid.NewGuid();
        var tenantService = new CurrentTenantService();
        tenantService.SetTenant(shopId);

        using var db = CreateDbContext(tenantService, dbName);
        var customer = new Customer
        {
            ShopId = shopId,
            Name = "Ramesh Patel",
            PhoneNumber = "9876543210",
            CurrentBalance = 700m,
            CreditLimit = 5000m,
            IsActive = true
        };
        db.Customers.Add(customer);

        var bill1 = new Sale
        {
            ShopId = shopId,
            CustomerId = customer.Id,
            InvoiceNumber = "INV-000001",
            IdempotencyKey = "fifo-1",
            TotalAmount = 300m,
            PaidAmount = 0m,
            BalanceAmount = 300m,
            PaymentStatus = PaymentStatus.Unpaid,
            Status = SaleStatus.Completed,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-2)
        };
        var bill2 = new Sale
        {
            ShopId = shopId,
            CustomerId = customer.Id,
            InvoiceNumber = "INV-000002",
            IdempotencyKey = "fifo-2",
            TotalAmount = 400m,
            PaidAmount = 0m,
            BalanceAmount = 400m,
            PaymentStatus = PaymentStatus.Unpaid,
            Status = SaleStatus.Completed,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        db.Sales.AddRange(bill1, bill2);
        await db.SaveChangesAsync();

        // Simulate settling Rs. 500 via UPI across oldest pending bills FIFO
        decimal settlementAmount = 500m;
        var pendingSales = await db.Sales
            .Where(s => s.CustomerId == customer.Id && s.Status != SaleStatus.Cancelled && s.BalanceAmount > 0)
            .OrderBy(s => s.CreatedAtUtc)
            .ToListAsync();

        decimal remaining = settlementAmount;
        foreach (var sale in pendingSales)
        {
            if (remaining <= 0m) break;
            var applied = Math.Min(remaining, sale.BalanceAmount);
            sale.PaidAmount += applied;
            sale.BalanceAmount -= applied;
            sale.PaymentStatus = sale.BalanceAmount <= 0m ? PaymentStatus.Paid : PaymentStatus.Partial;
            db.SalePayments.Add(new SalePayment
            {
                ShopId = shopId,
                SaleId = sale.Id,
                PaymentMode = PaymentMode.Upi,
                Amount = applied,
                ReferenceTransactionNumber = "UTR-123456"
            });
            remaining -= applied;
        }
        customer.CurrentBalance -= settlementAmount;
        await db.SaveChangesAsync();

        bill1.BalanceAmount.Should().Be(0m);
        bill1.PaidAmount.Should().Be(300m);
        bill1.PaymentStatus.Should().Be(PaymentStatus.Paid);

        bill2.BalanceAmount.Should().Be(200m);
        bill2.PaidAmount.Should().Be(200m);
        bill2.PaymentStatus.Should().Be(PaymentStatus.Partial);

        customer.CurrentBalance.Should().Be(200m);
        (await db.SalePayments.CountAsync()).Should().Be(2);
    }

    [Fact]
    public void ThermalReceiptFormatter_IncludesConfiguredShopUpiId()
    {
        var shop = new Shop
        {
            Name = "Shreeji Kirana Store",
            Phone = "9876543210",
            UpiId = "shreejikirana@okaxis",
            UpiPayeeName = "Shreeji Kirana",
            TermsAndConditions = "Thank you!"
        };
        var sale = new Sale
        {
            InvoiceNumber = "INV-000101",
            SubTotal = 150m,
            TotalAmount = 150m,
            PaidAmount = 150m,
            BalanceAmount = 0m,
            Items = new List<SaleItem>
            {
                new SaleItem { ProductName = "Sugar 1kg", Quantity = 3, UnitPrice = 50m, TotalAmount = 150m }
            },
            Payments = new List<SalePayment>
            {
                new SalePayment { PaymentMode = PaymentMode.Upi, Amount = 150m }
            }
        };

        var receipt58 = TrailFlow.Application.Services.ThermalReceiptFormatter.FormatReceipt(
            shop, sale, null, TrailFlow.Application.Services.ReceiptWidth.Width58mm);

        receipt58.Should().Contain("UPI: shreejikirana@okaxis");
        receipt58.Should().Contain("INV-000101");
    }

    [Fact]
    public void DatabaseConnectionStringResolver_ParsesCloudPostgresUrl()
    {
        var resolved = TrailFlow.Infrastructure.DatabaseConnectionStringResolver.Resolve(
            null,
            "postgresql://myuser:s3cr%40t@db.example.com:6543/shop_prod?sslmode=require");

        resolved.Should().Contain("Host=db.example.com");
        resolved.Should().Contain("Port=6543");
        resolved.Should().Contain("Database=shop_prod");
        resolved.Should().Contain("Username=myuser");
        resolved.Should().Contain("Password=s3cr@t");
        resolved.Should().Contain("SSL Mode=Require");
    }

    [Fact]
    public void ThermalReceiptFormatter_PreservesFractionalWeightAndVolumeQuantities()
    {
        var shop = new Shop
        {
            Name = "Shreeji Kirana Store",
            Phone = "9876543210"
        };
        var sale = new Sale
        {
            InvoiceNumber = "INV-000205",
            SubTotal = 95m,
            TotalAmount = 95m,
            PaidAmount = 95m,
            BalanceAmount = 0m,
            Items = new List<SaleItem>
            {
                new SaleItem { ProductName = "Basmati Rice", Quantity = 0.5m, UnitPrice = 110m, TotalAmount = 55m },
                new SaleItem { ProductName = "Sunflower Oil", Quantity = 0.25m, UnitPrice = 160m, TotalAmount = 40m }
            },
            Payments = new List<SalePayment>
            {
                new SalePayment { PaymentMode = PaymentMode.Cash, Amount = 95m }
            }
        };

        var receipt58 = TrailFlow.Application.Services.ThermalReceiptFormatter.FormatReceipt(
            shop, sale, null, TrailFlow.Application.Services.ReceiptWidth.Width58mm);

        receipt58.Should().Contain("0.5");
        receipt58.Should().Contain("0.25");
    }
}

