using TrailFlow.Domain.Common;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Domain.Entities;

public class Category : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public Category? ParentCategory { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}

public class Unit : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string Name { get; set; } = string.Empty; // e.g., "Kilogram", "Piece"
    public string Symbol { get; set; } = string.Empty; // e.g., "kg", "pcs"
    public BaseUnitType BaseType { get; set; } = BaseUnitType.Piece;
    public decimal ConversionFactor { get; set; } = 1.0m;
    public bool IsActive { get; set; } = true;
}

public class TaxRate : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string Name { get; set; } = string.Empty; // e.g., "GST 18%"
    public decimal RatePercentage { get; set; } // 18.00
    public decimal CgstRate { get; set; } // 9.00
    public decimal SgstRate { get; set; } // 9.00
    public decimal IgstRate { get; set; } // 18.00
    public bool IsActive { get; set; } = true;
}

