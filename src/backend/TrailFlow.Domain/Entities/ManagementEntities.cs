using TrailFlow.Domain.Common;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Domain.Entities;

public class ExpenseCategory : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string Name { get; set; } = string.Empty; // Rent, Electricity, Salary, Transport, Maintenance, etc.
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Expense> Expenses { get; set; } = new List<Expense>();
}

public class Expense : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid ExpenseCategoryId { get; set; }
    public ExpenseCategory? Category { get; set; }

    public DateTime ExpenseDate { get; set; } = DateTime.UtcNow;
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ReceiptAttachmentUrl { get; set; }
}

public class SyncTransaction : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public string DeviceId { get; set; } = string.Empty;
    public Guid ClientEntityId { get; set; }
    public string EntityType { get; set; } = string.Empty; // Sale, Customer, Product, etc.
    public string Action { get; set; } = string.Empty; // Create, Update, Delete
    public string PayloadJson { get; set; } = string.Empty;
    public SyncStatus Status { get; set; } = SyncStatus.Pending;
    public string? ErrorMessage { get; set; }
    public long ServerAppliedVersion { get; set; }
}

public class AuditLog : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid? UserId { get; set; }
    public string Action { get; set; } = string.Empty; // e.g. "PRODUCT_PRICE_UPDATED", "INVOICE_CANCELLED"
    public string EntityName { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

