using TrailFlow.Domain.Common;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Domain.Entities;

public class Purchase : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public string PurchaseBillNumber { get; set; } = string.Empty; // Supplier's invoice #
    public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;

    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal BalanceAmount { get; set; }

    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Paid;
    public string? Notes { get; set; }

    public ICollection<PurchaseItem> Items { get; set; } = new List<PurchaseItem>();
    public ICollection<PurchasePayment> Payments { get; set; } = new List<PurchasePayment>();
    public ICollection<PurchaseReturn> Returns { get; set; } = new List<PurchaseReturn>();
}

public class PurchaseItem : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TaxRatePercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class PurchasePayment : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }

    public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
    public decimal Amount { get; set; }
    public string? ReferenceTransactionNumber { get; set; }
}

public class PurchaseReturn : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }

    public string DebitNoteNumber { get; set; } = string.Empty;
    public decimal RefundAmount { get; set; }
    public string? Reason { get; set; }

    public ICollection<PurchaseReturnItem> Items { get; set; } = new List<PurchaseReturnItem>();
}

public class PurchaseReturnItem : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid PurchaseReturnId { get; set; }
    public PurchaseReturn? PurchaseReturn { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalAmount { get; set; }
}

