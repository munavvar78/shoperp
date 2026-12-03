using TrailFlow.Domain.Common;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Domain.Entities;

public class Shop : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public BusinessType BusinessType { get; set; } = BusinessType.KiranaGrocery;
    public string? Gstin { get; set; }
    public string AddressLine1 { get; set; } = string.Empty;
    public string? AddressLine2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = "24"; // Default Gujarat, ISO 3779 / GST State Code
    public string Pincode { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string InvoicePrefix { get; set; } = "INV-";
    public long NextInvoiceNumber { get; set; } = 1;
    public string? TermsAndConditions { get; set; }
    public bool IsGstRegistered { get; set; } = false;
    public bool AllowNegativeStock { get; set; } = false;

    // UPI & QR Payment Settings
    public string? UpiId { get; set; }
    public string? UpiPayeeName { get; set; }
    public string? UpiQrImageUrl { get; set; }
    public string PreferredQrMode { get; set; } = "Dynamic"; // "Dynamic" | "Uploaded"

    public ICollection<ShopUser> ShopUsers { get; set; } = new List<ShopUser>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<Category> Categories { get; set; } = new List<Category>();
    public ICollection<Customer> Customers { get; set; } = new List<Customer>();
    public ICollection<Supplier> Suppliers { get; set; } = new List<Supplier>();
    public ICollection<Sale> Sales { get; set; } = new List<Sale>();
    public ICollection<Purchase> Purchases { get; set; } = new List<Purchase>();
}

public class ShopUser : BaseEntity, IShopScopedEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public RoleType Role { get; set; } = RoleType.Cashier;
    public bool IsActive { get; set; } = true;
    public string? PermissionsJson { get; set; }
}

