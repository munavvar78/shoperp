using Microsoft.EntityFrameworkCore;
using Moq;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Infrastructure.Persistence;

namespace TrailFlow.UnitTests.Security;

public class SecurityAndTenantIsolationTests
{
    [Fact]
    public async Task CrossTenantQueryFilter_PreventsDataLeakageBetweenShops()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var shop1Id = Guid.NewGuid();
        var shop2Id = Guid.NewGuid();

        // 1. Context scoped to Shop 1
        var tenantMock1 = new Mock<ICurrentTenantService>();
        tenantMock1.Setup(t => t.ShopId).Returns(shop1Id);
        tenantMock1.Setup(t => t.HasShopContext).Returns(true);

        using (var db1 = new ApplicationDbContext(options, tenantMock1.Object))
        {
            db1.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                ShopId = shop1Id,
                Name = "Basmati Rice 5kg (Shop 1 Secret Cost)",
                Barcode = "8901234567890",
                PurchasePrice = 280.00m,
                SellingPrice = 350.00m,
                CurrentStock = 100
            });
            await db1.SaveChangesAsync();
        }

        // 2. Context scoped to Shop 2 (Attacker or another shopkeeper)
        var tenantMock2 = new Mock<ICurrentTenantService>();
        tenantMock2.Setup(t => t.ShopId).Returns(shop2Id);
        tenantMock2.Setup(t => t.HasShopContext).Returns(true);

        using (var db2 = new ApplicationDbContext(options, tenantMock2.Object))
        {
            db2.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                ShopId = shop2Id,
                Name = "Shop 2 Product",
                Barcode = "9999999999999",
                PurchasePrice = 10.00m,
                SellingPrice = 20.00m,
                CurrentStock = 50
            });
            await db2.SaveChangesAsync();

            // Attacker in Shop 2 queries all products
            var shop2Products = await db2.Products.ToListAsync();

            // Must ONLY see Shop 2's products, never Shop 1's products
            Assert.Single(shop2Products);
            Assert.Equal(shop2Id, shop2Products[0].ShopId);
            Assert.Equal("Shop 2 Product", shop2Products[0].Name);

            // Directly probing by barcode of Shop 1 product returns empty
            var probedProduct = await db2.Products.FirstOrDefaultAsync(p => p.Barcode == "8901234567890");
            Assert.Null(probedProduct);
        }
    }

    [Fact]
    public async Task CustomerUdharLedger_CannotBeAccessedCrossTenant()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var shopA = Guid.NewGuid();
        var shopB = Guid.NewGuid();

        var tenantA = new Mock<ICurrentTenantService>();
        tenantA.Setup(t => t.ShopId).Returns(shopA);
        tenantA.Setup(t => t.HasShopContext).Returns(true);

        using (var dbA = new ApplicationDbContext(options, tenantA.Object))
        {
            var customerA = new Customer
            {
                Id = Guid.NewGuid(),
                ShopId = shopA,
                Name = "Ramesh (VIP Udhar)",
                PhoneNumber = "+919800011111",
                CurrentBalance = 15000.00m
            };
            dbA.Customers.Add(customerA);
            await dbA.SaveChangesAsync();
        }

        var tenantB = new Mock<ICurrentTenantService>();
        tenantB.Setup(t => t.ShopId).Returns(shopB);
        tenantB.Setup(t => t.HasShopContext).Returns(true);

        using (var dbB = new ApplicationDbContext(options, tenantB.Object))
        {
            var queriedCustomers = await dbB.Customers.ToListAsync();
            Assert.Empty(queriedCustomers);
        }
    }
}

