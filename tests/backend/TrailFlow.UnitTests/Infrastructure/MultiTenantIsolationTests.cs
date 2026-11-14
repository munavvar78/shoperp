using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Infrastructure;

public class MultiTenantIsolationTests
{
    private ApplicationDbContext CreateContext(CurrentTenantService tenantService, string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        return new ApplicationDbContext(options, tenantService);
    }

    [Fact]
    public async Task QueryFilters_ShouldStrictlyIsolateProductsBetweenDifferentShops()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString();
        var shopA = Guid.NewGuid();
        var shopB = Guid.NewGuid();

        var tenantService = new CurrentTenantService();

        // 1. Seed data for Shop A and Shop B
        tenantService.Clear(); // Global admin context allows seeing all
        using (var seedContext = CreateContext(tenantService, dbName))
        {
            seedContext.Products.AddRange(
                new Product { ShopId = shopA, Name = "Shop A Maggi 2-Minute", SellingPrice = 14m, CurrentStock = 100m },
                new Product { ShopId = shopA, Name = "Shop A Tata Tea 250g", SellingPrice = 90m, CurrentStock = 50m },
                new Product { ShopId = shopB, Name = "Shop B Dolo 650", SellingPrice = 30m, CurrentStock = 200m }
            );
            await seedContext.SaveChangesAsync();
        }

        // 2. Act as Cashier of Shop A
        tenantService.SetTenant(shopA);
        using (var contextShopA = CreateContext(tenantService, dbName))
        {
            var shopAProducts = await contextShopA.Products.ToListAsync();

            // Assert: Shop A must ONLY see its 2 products, never Shop B's
            shopAProducts.Should().HaveCount(2);
            shopAProducts.Should().OnlyContain(p => p.ShopId == shopA);
            shopAProducts.Should().NotContain(p => p.Name.Contains("Dolo 650"));
        }

        // 3. Act as Cashier of Shop B
        tenantService.SetTenant(shopB);
        using (var contextShopB = CreateContext(tenantService, dbName))
        {
            var shopBProducts = await contextShopB.Products.ToListAsync();

            // Assert: Shop B must ONLY see its 1 product
            shopBProducts.Should().HaveCount(1);
            shopBProducts.Should().OnlyContain(p => p.ShopId == shopB);
            shopBProducts[0].Name.Should().Be("Shop B Dolo 650");
        }
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldAutomaticallyAssignCurrentShopId_WhenAddedEntityHasEmptyShopId()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString();
        var shopId = Guid.NewGuid();
        var tenantService = new CurrentTenantService();
        tenantService.SetTenant(shopId);

        using (var context = CreateContext(tenantService, dbName))
        {
            var productWithoutExplicitShopId = new Product
            {
                Name = "Haldiram Bhujia 400g",
                SellingPrice = 120m,
                CurrentStock = 20m
                // Notice: ShopId is not explicitly set (Guid.Empty)
            };

            context.Products.Add(productWithoutExplicitShopId);
            await context.SaveChangesAsync();

            // Assert: The context automatically assigned current tenant ShopId
            productWithoutExplicitShopId.ShopId.Should().Be(shopId);
            productWithoutExplicitShopId.CreatedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        }
    }
}

