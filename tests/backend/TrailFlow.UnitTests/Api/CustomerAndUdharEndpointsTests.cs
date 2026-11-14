using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Api;

public class CustomerAndUdharEndpointsTests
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
    public async Task CreateCustomer_WithCreditLimit_ShouldPersistSuccessfully()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var customer = new Customer
        {
            ShopId = shopId,
            Name = "Mitesh Vora",
            PhoneNumber = "+919876501234",
            CreditLimit = 10000m,
            CurrentBalance = 0m,
            IsActive = true
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        // Assert
        var saved = await context.Customers.FindAsync(customer.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("Mitesh Vora");
        saved.CreditLimit.Should().Be(10000m);
        saved.CurrentBalance.Should().Be(0m);
    }

    [Fact]
    public async Task RecordRepayment_ShouldDecreaseOutstandingBalanceAndRecordCustomerLedger()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var customer = new Customer
        {
            ShopId = shopId,
            Name = "Prakash Bhai",
            PhoneNumber = "9824054321",
            CurrentBalance = 3500m // 3500 Udhar
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        // Act: Customer pays 2000 in cash
        decimal payment = 2000m;
        customer.CurrentBalance -= payment;

        var ledger = new CustomerLedger
        {
            ShopId = shopId,
            CustomerId = customer.Id,
            DebitAmount = 0m,
            CreditAmount = payment,
            BalanceAfterTransaction = customer.CurrentBalance,
            Description = "Cash Udhar Repayment"
        };
        context.CustomerLedgerEntries.Add(ledger);
        await context.SaveChangesAsync();

        // Assert
        customer.CurrentBalance.Should().Be(1500m);

        var ledgerRecord = await context.CustomerLedgerEntries
            .FirstOrDefaultAsync(l => l.CustomerId == customer.Id);

        ledgerRecord.Should().NotBeNull();
        ledgerRecord!.CreditAmount.Should().Be(2000m);
        ledgerRecord.BalanceAfterTransaction.Should().Be(1500m);
    }

    [Fact]
    public async Task WhatsAppReminder_ShouldGenerateAccurateTextAndUrl()
    {
        // Arrange
        var (context, tenantService) = CreateTestHarness(Guid.NewGuid().ToString());
        var shopId = Guid.NewGuid();
        tenantService.SetTenant(shopId);

        var shop = new Shop
        {
            Id = shopId,
            Name = "Gayatri Supermarket"
        };
        context.Shops.Add(shop);

        var customer = new Customer
        {
            ShopId = shopId,
            Name = "Ketan Shah",
            PhoneNumber = "+919909012345",
            CurrentBalance = 4250m
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        // Act
        var message = $"Dear {customer.Name}, this is a gentle reminder from {shop.Name}. Your outstanding Udhar balance is Rs. {customer.CurrentBalance:N2}. Kindly settle the bill at your convenience. Thank you!";
        var phone = customer.PhoneNumber.Replace("+", "").Replace(" ", "").Trim();
        var encodedMessage = Uri.EscapeDataString(message);
        var whatsappUrl = $"https://wa.me/{phone}?text={encodedMessage}";

        // Assert
        message.Should().Contain("Ketan Shah");
        message.Should().Contain("Gayatri Supermarket");
        message.Should().Contain("4,250.00");
        whatsappUrl.Should().StartWith("https://wa.me/919909012345?text=");
    }
}

