using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Domain.Exceptions;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;
using Xunit;

namespace TrailFlow.UnitTests.Domain;

public class ProductStockInvariantsTests
{
    [Fact]
    public void DeductStock_WhenSufficientStock_ShouldReduceCurrentStock()
    {
        // Arrange
        var product = new Product
        {
            Name = "Tata Salt 1kg",
            CurrentStock = 50m,
            MinStockAlertLevel = 10m
        };

        // Act
        product.DeductStock(15m, allowNegativeStock: false);

        // Assert
        product.CurrentStock.Should().Be(35m);
        product.IsLowStock.Should().BeFalse();
    }

    [Fact]
    public void DeductStock_WhenStockDropsBelowAlertLevel_ShouldMarkAsLowStock()
    {
        // Arrange
        var product = new Product
        {
            Name = "Amul Butter 500g",
            CurrentStock = 12m,
            MinStockAlertLevel = 5m
        };

        // Act
        product.DeductStock(8m, allowNegativeStock: false);

        // Assert
        product.CurrentStock.Should().Be(4m);
        product.IsLowStock.Should().BeTrue();
    }

    [Fact]
    public void DeductStock_WhenInsufficientStockAndNegativeDisallowed_ShouldThrowInsufficientStockException()
    {
        // Arrange
        var product = new Product
        {
            Name = "Aashirvaad Atta 5kg",
            CurrentStock = 2m,
            MinStockAlertLevel = 5m
        };

        // Act
        var act = () => product.DeductStock(5m, allowNegativeStock: false);

        // Assert
        act.Should().Throw<InsufficientStockException>()
            .WithMessage("*Insufficient stock*");
    }

    [Fact]
    public void DeductStock_WhenInsufficientStockAndNegativeAllowed_ShouldAllowNegativeBalance()
    {
        // Arrange
        var product = new Product
        {
            Name = "Fortune Oil 1L",
            CurrentStock = 1m
        };

        // Act
        product.DeductStock(3m, allowNegativeStock: true);

        // Assert
        product.CurrentStock.Should().Be(-2m);
    }

    [Fact]
    public void AddStock_ShouldIncrementCurrentStock()
    {
        // Arrange
        var product = new Product
        {
            Name = "Parle-G Biscuit 250g",
            CurrentStock = 10m
        };

        // Act
        product.AddStock(25m);

        // Assert
        product.CurrentStock.Should().Be(35m);
    }
}

