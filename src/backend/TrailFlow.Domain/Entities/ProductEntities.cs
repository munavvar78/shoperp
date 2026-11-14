using TrailFlow.Domain.Common;
using TrailFlow.Domain.Enums;
using TrailFlow.Domain.Exceptions;

namespace TrailFlow.Domain.Entities;

public class Product : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }

    public Guid? UnitId { get; set; }
    public Unit? Unit { get; set; }

    public Guid? TaxRateId { get; set; }
    public TaxRate? TaxRate { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string? HsnCode { get; set; }
    public string? Brand { get; set; }

    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal Mrp { get; set; }

    public decimal CurrentStock { get; set; }
    public decimal MinStockAlertLevel { get; set; }

    public DateTime? ExpiryDate { get; set; }
    public string? BatchNumber { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public bool IsLowStock => CurrentStock <= MinStockAlertLevel;

    public void AddStock(decimal quantity)
    {
        if (quantity < 0)
            throw new ArgumentException("Quantity to add cannot be negative.", nameof(quantity));

        CurrentStock += quantity;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void DeductStock(decimal quantity, bool allowNegativeStock = false)
    {
        if (quantity < 0)
            throw new ArgumentException("Quantity to deduct cannot be negative.", nameof(quantity));

        if (!allowNegativeStock && CurrentStock < quantity)
            throw new InsufficientStockException(Id, quantity, CurrentStock);

        CurrentStock -= quantity;
        UpdatedAtUtc = DateTime.UtcNow;
    }
}

public class ProductVariant : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public string VariantName { get; set; } = string.Empty; // e.g., "500g", "1kg", "Red-XL"
    public string Sku { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public decimal AdditionalPrice { get; set; }
    public decimal CurrentStock { get; set; }
    public bool IsActive { get; set; } = true;
}

public class StockMovement : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public Guid? VariantId { get; set; }
    public ProductVariant? Variant { get; set; }

    public StockMovementType MovementType { get; set; }
    public decimal Quantity { get; set; } // Positive for inbound (Purchase/Return), Negative for outbound (Sale/Damage)
    public decimal RemainingStockSnapshot { get; set; }
    public decimal UnitCost { get; set; }
    public Guid? ReferenceId { get; set; } // SaleId, PurchaseId, ReturnId, etc.
    public string? Notes { get; set; }
}

