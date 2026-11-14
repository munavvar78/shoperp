using FluentAssertions;
using TrailFlow.Application.Services;
using Xunit;

namespace TrailFlow.UnitTests.Application;

public class GstCalculationServiceTests
{
    private readonly GstCalculationService _sut = new();

    [Fact]
    public void CalculateInvoice_IntraState_SplitsTaxEquallyBetweenCgstAndSgst()
    {
        // Arrange
        // Shop in Gujarat (24), Customer in Gujarat (24)
        var items = new List<GstItemInput>
        {
            new(
                ProductId: Guid.NewGuid(),
                ProductName: "Cadbury Dairy Milk Silk",
                HsnCode: "1806",
                Quantity: 2m,
                UnitPrice: 100m, // Gross = 200
                ItemDiscount: 0m,
                TaxRatePercentage: 18m, // GST 18%
                PurchaseCostPerUnit: 80m
            )
        };

        // Act
        var result = _sut.CalculateInvoice(shopStateCode: "24", customerStateCode: "24", items);

        // Assert
        result.SubTotal.Should().Be(200m);
        result.TaxableAmount.Should().Be(200m);
        result.TotalCgst.Should().Be(18m); // 9% of 200
        result.TotalSgst.Should().Be(18m); // 9% of 200
        result.TotalIgst.Should().Be(0m);
        result.TotalTax.Should().Be(36m);
        result.ExactTotal.Should().Be(236m);
        result.RoundOff.Should().Be(0m);
        result.FinalPayableAmount.Should().Be(236m);
    }

    [Fact]
    public void CalculateInvoice_InterState_AppliesFullTaxAsIgst()
    {
        // Arrange
        // Shop in Gujarat (24), Customer in Maharashtra (27)
        var items = new List<GstItemInput>
        {
            new(
                ProductId: Guid.NewGuid(),
                ProductName: "LED Monitor 24-inch",
                HsnCode: "8471",
                Quantity: 1m,
                UnitPrice: 10000m,
                ItemDiscount: 500m, // Taxable = 9500
                TaxRatePercentage: 18m,
                PurchaseCostPerUnit: 8000m
            )
        };

        // Act
        var result = _sut.CalculateInvoice(shopStateCode: "24", customerStateCode: "27", items);

        // Assert
        result.SubTotal.Should().Be(10000m);
        result.TotalDiscount.Should().Be(500m);
        result.TaxableAmount.Should().Be(9500m);
        result.TotalCgst.Should().Be(0m);
        result.TotalSgst.Should().Be(0m);
        result.TotalIgst.Should().Be(1710m); // 18% of 9500
        result.TotalTax.Should().Be(1710m);
        result.FinalPayableAmount.Should().Be(11210m);
    }

    [Fact]
    public void CalculateInvoice_WithItemAndBillDiscount_DistributesDiscountAndComputesRoundOff()
    {
        // Arrange
        // Items with odd decimals to verify round-off calculation to nearest rupee
        var items = new List<GstItemInput>
        {
            new(
                ProductId: Guid.NewGuid(),
                ProductName: "Loose Basmati Rice",
                HsnCode: "1006",
                Quantity: 3.5m,
                UnitPrice: 85m, // Gross = 297.50
                ItemDiscount: 10m, // 287.50
                TaxRatePercentage: 5m, // 5% GST
                PurchaseCostPerUnit: 70m
            )
        };

        // Act
        var result = _sut.CalculateInvoice(shopStateCode: "24", customerStateCode: "24", items, billDiscount: 15m);

        // Assert
        result.SubTotal.Should().Be(297.50m);
        result.TotalDiscount.Should().Be(25.00m); // 10 item + 15 bill
        result.TaxableAmount.Should().Be(272.50m);
        
        // 5% of 272.50 = 13.625 -> CGST 6.81, SGST 6.81 -> Total tax = 13.62
        result.TotalCgst.Should().Be(6.81m);
        result.TotalSgst.Should().Be(6.81m);
        result.ExactTotal.Should().Be(286.12m);
        result.FinalPayableAmount.Should().Be(286.00m);
        result.RoundOff.Should().Be(-0.12m);
    }
}

