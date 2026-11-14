using TrailFlow.Domain.Common;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Domain.Entities;

public class Sale : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;
    public InvoiceType InvoiceType { get; set; } = InvoiceType.GstInvoice;

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal RoundOff { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal BalanceAmount { get; set; }

    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Paid;
    public SaleStatus Status { get; set; } = SaleStatus.Completed;

    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Notes { get; set; }

    public ICollection<SaleItem> Items { get; set; } = new List<SaleItem>();
    public ICollection<SalePayment> Payments { get; set; } = new List<SalePayment>();
    public ICollection<SalesReturn> Returns { get; set; } = new List<SalesReturn>();
}

public class SaleItem : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public Guid? VariantId { get; set; }
    public ProductVariant? Variant { get; set; }

    public string ProductName { get; set; } = string.Empty;
    public string? HsnCode { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; } // Selling Price per unit
    public decimal DiscountAmount { get; set; }
    public decimal TaxRatePercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PurchaseCostPerUnit { get; set; } // For accurate profit calculation!
}

public class SalePayment : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }

    public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
    public decimal Amount { get; set; }
    public string? ReferenceTransactionNumber { get; set; } // UPI reference / card auth code
}

public class SalesReturn : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }

    public string ReturnNumber { get; set; } = string.Empty;
    public decimal RefundAmount { get; set; }
    public string? Reason { get; set; }

    public ICollection<SalesReturnItem> Items { get; set; } = new List<SalesReturnItem>();
}

public class SalesReturnItem : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid SalesReturnId { get; set; }
    public SalesReturn? SalesReturn { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal RefundAmount { get; set; }
    public bool IsRestocked { get; set; } // True if physically verified and returned to stock
}

