namespace TrailFlow.Domain.Enums;

public enum RoleType
{
    Owner = 1,
    Manager = 2,
    Cashier = 3,
    InventoryManager = 4
}

public enum BusinessType
{
    KiranaGrocery = 1,
    MedicalPharmacy = 2,
    ClothingApparel = 3,
    Electronics = 4,
    Hardware = 5,
    GeneralRetail = 6,
    SmallWholesale = 7,
    Stationery = 8,
    MobileAccessories = 9,
    Other = 10
}

public enum InvoiceType
{
    GstInvoice = 1,
    BillOfSupply = 2,
    NonGstRetail = 3
}

public enum PaymentMode
{
    Cash = 1,
    Upi = 2,
    Card = 3,
    CreditUdhar = 4,
    Split = 5
}

public enum PaymentStatus
{
    Unpaid = 1,
    Partial = 2,
    Paid = 3
}

public enum SaleStatus
{
    Completed = 1,
    ReturnedPartial = 2,
    ReturnedFull = 3,
    Cancelled = 4
}

public enum StockMovementType
{
    Sale = 1,
    Purchase = 2,
    SaleReturn = 3,
    PurchaseReturn = 4,
    AdjustmentUp = 5,
    AdjustmentDown = 6,
    DamagedGoods = 7
}

public enum BaseUnitType
{
    Piece = 1,
    Kilogram = 2,
    Gram = 3,
    Litre = 4,
    Millilitre = 5,
    Box = 6,
    Packet = 7,
    Dozen = 8,
    Meter = 9,
    Custom = 10
}

public enum SyncStatus
{
    Pending = 1,
    Applied = 2,
    Conflict = 3,
    Rejected = 4
}

