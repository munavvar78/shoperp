using TrailFlow.Domain.Common;

namespace TrailFlow.Domain.Entities;

public class Customer : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string Name { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? Gstin { get; set; }
    public string? StateCode { get; set; }
    public decimal CreditLimit { get; set; } // Max allowed credit
    public decimal CurrentBalance { get; set; } // Positive means customer owes shopkeeper (Udhar)
    public bool IsActive { get; set; } = true;

    public ICollection<CustomerLedger> LedgerEntries { get; set; } = new List<CustomerLedger>();
}

public class CustomerLedger : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public decimal DebitAmount { get; set; } // Increase in Udhar (Credit Sale)
    public decimal CreditAmount { get; set; } // Payment received from customer (Cash/UPI)
    public decimal BalanceAfterTransaction { get; set; }
    public Guid? ReferenceId { get; set; } // SaleId or PaymentReceiptId
    public string? Description { get; set; }
}

public class Supplier : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? Gstin { get; set; }
    public string? StateCode { get; set; }
    public decimal CurrentBalance { get; set; } // Positive means shopkeeper owes supplier
    public bool IsActive { get; set; } = true;

    public ICollection<SupplierLedger> LedgerEntries { get; set; } = new List<SupplierLedger>();
}

public class SupplierLedger : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public decimal CreditAmount { get; set; } // Purchase on credit (payable increases)
    public decimal DebitAmount { get; set; } // Payment disbursed to supplier
    public decimal BalanceAfterTransaction { get; set; }
    public Guid? ReferenceId { get; set; } // PurchaseId or PaymentId
    public string? Description { get; set; }
}

