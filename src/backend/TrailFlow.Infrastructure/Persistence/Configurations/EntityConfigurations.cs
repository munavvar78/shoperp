using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TrailFlow.Domain.Entities;

namespace TrailFlow.Infrastructure.Persistence.Configurations;

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.HasKey(rt => rt.Id);
        builder.Property(rt => rt.TokenHash).HasMaxLength(256).IsRequired();
        builder.Property(rt => rt.DeviceId).HasMaxLength(100).IsRequired();
        builder.HasIndex(rt => rt.TokenHash).IsUnique();
        builder.HasIndex(rt => rt.UserId);
        builder.HasIndex(rt => rt.TokenFamily);
    }
}

public class OtpVerificationConfiguration : IEntityTypeConfiguration<OtpVerification>
{
    public void Configure(EntityTypeBuilder<OtpVerification> builder)
    {
        builder.HasKey(o => o.Id);
        builder.Property(o => o.PhoneNumber).HasMaxLength(15).IsRequired();
        builder.Property(o => o.OtpCodeHash).HasMaxLength(256).IsRequired();
        builder.HasIndex(o => new { o.PhoneNumber, o.ExpiresAtUtc });
    }
}

public class ShopConfiguration : IEntityTypeConfiguration<Shop>
{
    public void Configure(EntityTypeBuilder<Shop> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(150).IsRequired();
        builder.Property(s => s.Gstin).HasMaxLength(15);
        builder.Property(s => s.Phone).HasMaxLength(15).IsRequired();
        builder.Property(s => s.StateCode).HasMaxLength(2).IsRequired();
        builder.Property(s => s.InvoicePrefix).HasMaxLength(10).IsRequired();
        builder.Property(s => s.UpiId).HasMaxLength(100);
        builder.Property(s => s.UpiPayeeName).HasMaxLength(120);
        builder.Property(s => s.UpiQrImageUrl).HasMaxLength(500);
        builder.Property(s => s.PreferredQrMode).HasMaxLength(20).HasDefaultValue("Dynamic").IsRequired();
        
        builder.HasIndex(s => s.Gstin);
        builder.HasIndex(s => s.Phone);
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Sku).HasMaxLength(50);
        builder.Property(p => p.Barcode).HasMaxLength(50);
        builder.Property(p => p.HsnCode).HasMaxLength(10);
        builder.Property(p => p.Brand).HasMaxLength(100);

        builder.Property(p => p.PurchasePrice).HasPrecision(18, 2);
        builder.Property(p => p.SellingPrice).HasPrecision(18, 2);
        builder.Property(p => p.Mrp).HasPrecision(18, 2);
        builder.Property(p => p.CurrentStock).HasPrecision(18, 3);
        builder.Property(p => p.MinStockAlertLevel).HasPrecision(18, 3);

        builder.HasIndex(p => new { p.ShopId, p.Barcode });
        builder.HasIndex(p => new { p.ShopId, p.Sku });
        builder.HasIndex(p => new { p.ShopId, p.Name });

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(p => p.Unit)
            .WithMany()
            .HasForeignKey(p => p.UnitId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(p => p.TaxRate)
            .WithMany()
            .HasForeignKey(p => p.TaxRateId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.HasKey(sm => sm.Id);
        builder.Property(sm => sm.Quantity).HasPrecision(18, 3);
        builder.Property(sm => sm.RemainingStockSnapshot).HasPrecision(18, 3);
        builder.Property(sm => sm.UnitCost).HasPrecision(18, 2);
        builder.Property(sm => sm.Notes).HasMaxLength(255);

        builder.HasIndex(sm => new { sm.ShopId, sm.ProductId, sm.CreatedAtUtc });
        builder.HasIndex(sm => sm.ReferenceId);

        builder.HasOne(sm => sm.Product)
            .WithMany(p => p.StockMovements)
            .HasForeignKey(sm => sm.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.InvoiceNumber).HasMaxLength(50).IsRequired();
        builder.Property(s => s.IdempotencyKey).HasMaxLength(64).IsRequired();

        builder.Property(s => s.SubTotal).HasPrecision(18, 2);
        builder.Property(s => s.DiscountAmount).HasPrecision(18, 2);
        builder.Property(s => s.TaxableAmount).HasPrecision(18, 2);
        builder.Property(s => s.CgstAmount).HasPrecision(18, 2);
        builder.Property(s => s.SgstAmount).HasPrecision(18, 2);
        builder.Property(s => s.IgstAmount).HasPrecision(18, 2);
        builder.Property(s => s.TotalAmount).HasPrecision(18, 2);
        builder.Property(s => s.RoundOff).HasPrecision(6, 2);
        builder.Property(s => s.PaidAmount).HasPrecision(18, 2);
        builder.Property(s => s.BalanceAmount).HasPrecision(18, 2);

        builder.HasIndex(s => new { s.ShopId, s.InvoiceNumber }).IsUnique();
        builder.HasIndex(s => new { s.ShopId, s.IdempotencyKey }).IsUnique();
        builder.HasIndex(s => new { s.ShopId, s.CreatedAtUtc });

        builder.HasOne(s => s.Customer)
            .WithMany()
            .HasForeignKey(s => s.CustomerId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(s => s.Items)
            .WithOne(i => i.Sale)
            .HasForeignKey(i => i.SaleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(s => s.Payments)
            .WithOne(p => p.Sale)
            .HasForeignKey(p => p.SaleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.HasKey(si => si.Id);
        builder.Property(si => si.ProductName).HasMaxLength(200).IsRequired();
        builder.Property(si => si.HsnCode).HasMaxLength(10);
        builder.Property(si => si.Quantity).HasPrecision(18, 3);
        builder.Property(si => si.UnitPrice).HasPrecision(18, 2);
        builder.Property(si => si.DiscountAmount).HasPrecision(18, 2);
        builder.Property(si => si.TaxRatePercentage).HasPrecision(6, 2);
        builder.Property(si => si.TaxAmount).HasPrecision(18, 2);
        builder.Property(si => si.TotalAmount).HasPrecision(18, 2);
        builder.Property(si => si.PurchaseCostPerUnit).HasPrecision(18, 2);

        builder.HasIndex(si => new { si.ShopId, si.SaleId });
    }
}

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(150).IsRequired();
        builder.Property(c => c.PhoneNumber).HasMaxLength(15).IsRequired();
        builder.Property(c => c.Gstin).HasMaxLength(15);
        builder.Property(c => c.CurrentBalance).HasPrecision(18, 2);
        builder.Property(c => c.CreditLimit).HasPrecision(18, 2);

        builder.HasIndex(c => new { c.ShopId, c.PhoneNumber });
        builder.HasIndex(c => new { c.ShopId, c.Name });
    }
}

public class CustomerLedgerConfiguration : IEntityTypeConfiguration<CustomerLedger>
{
    public void Configure(EntityTypeBuilder<CustomerLedger> builder)
    {
        builder.HasKey(cl => cl.Id);
        builder.Property(cl => cl.DebitAmount).HasPrecision(18, 2);
        builder.Property(cl => cl.CreditAmount).HasPrecision(18, 2);
        builder.Property(cl => cl.BalanceAfterTransaction).HasPrecision(18, 2);
        builder.Property(cl => cl.Description).HasMaxLength(255);

        builder.HasIndex(cl => new { cl.ShopId, cl.CustomerId, cl.CreatedAtUtc });
    }
}

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(150).IsRequired();
        builder.Property(s => s.PhoneNumber).HasMaxLength(15).IsRequired();
        builder.Property(s => s.Gstin).HasMaxLength(15);
        builder.Property(s => s.CurrentBalance).HasPrecision(18, 2);

        builder.HasIndex(s => new { s.ShopId, s.PhoneNumber });
        builder.HasIndex(s => new { s.ShopId, s.Name });
    }
}

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).HasMaxLength(150).IsRequired();
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Description).HasMaxLength(500);

        builder.HasIndex(e => new { e.ShopId, e.ExpenseDate });
    }
}

public class SyncTransactionConfiguration : IEntityTypeConfiguration<SyncTransaction>
{
    public void Configure(EntityTypeBuilder<SyncTransaction> builder)
    {
        builder.HasKey(st => st.Id);
        builder.Property(st => st.DeviceId).HasMaxLength(100).IsRequired();
        builder.Property(st => st.EntityType).HasMaxLength(50).IsRequired();
        builder.Property(st => st.Action).HasMaxLength(50).IsRequired();

        builder.HasIndex(st => new { st.ShopId, st.DeviceId, st.ClientEntityId });
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(al => al.Id);
        builder.Property(al => al.Action).HasMaxLength(100).IsRequired();
        builder.Property(al => al.EntityName).HasMaxLength(100).IsRequired();

        builder.HasIndex(al => new { al.ShopId, al.CreatedAtUtc });
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.PhoneNumber).HasMaxLength(20).IsRequired();
        builder.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        builder.HasIndex(u => u.PhoneNumber).IsUnique();
    }
}

public class ShopUserConfiguration : IEntityTypeConfiguration<ShopUser>
{
    public void Configure(EntityTypeBuilder<ShopUser> builder)
    {
        builder.HasKey(su => su.Id);
        builder.HasIndex(su => new { su.ShopId, su.UserId }).IsUnique();
    }
}

public class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.PurchaseBillNumber).HasMaxLength(50).IsRequired();
        builder.Property(p => p.SubTotal).HasPrecision(18, 2);
        builder.Property(p => p.TaxAmount).HasPrecision(18, 2);
        builder.Property(p => p.TotalAmount).HasPrecision(18, 2);
        builder.Property(p => p.PaidAmount).HasPrecision(18, 2);
        builder.Property(p => p.BalanceAmount).HasPrecision(18, 2);
        builder.HasIndex(p => new { p.ShopId, p.SupplierId, p.PurchaseBillNumber }).IsUnique();
        builder.HasIndex(p => new { p.ShopId, p.PurchaseDate });
    }
}

public class PurchaseItemConfiguration : IEntityTypeConfiguration<PurchaseItem>
{
    public void Configure(EntityTypeBuilder<PurchaseItem> builder)
    {
        builder.HasKey(pi => pi.Id);
        builder.Property(pi => pi.Quantity).HasPrecision(18, 3);
        builder.Property(pi => pi.UnitCost).HasPrecision(18, 2);
        builder.Property(pi => pi.TaxRatePercentage).HasPrecision(6, 2);
        builder.Property(pi => pi.TaxAmount).HasPrecision(18, 2);
        builder.Property(pi => pi.TotalAmount).HasPrecision(18, 2);
    }
}

public class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> builder)
    {
        builder.HasKey(sr => sr.Id);
        builder.Property(sr => sr.ReturnNumber).HasMaxLength(60).IsRequired();
        builder.Property(sr => sr.RefundAmount).HasPrecision(18, 2);
        builder.HasIndex(sr => new { sr.ShopId, sr.SaleId });
        builder.HasIndex(sr => new { sr.ShopId, sr.ReturnNumber }).IsUnique();
    }
}

public class SupplierLedgerConfiguration : IEntityTypeConfiguration<SupplierLedger>
{
    public void Configure(EntityTypeBuilder<SupplierLedger> builder)
    {
        builder.HasKey(sl => sl.Id);
        builder.Property(sl => sl.CreditAmount).HasPrecision(18, 2);
        builder.Property(sl => sl.DebitAmount).HasPrecision(18, 2);
        builder.Property(sl => sl.BalanceAfterTransaction).HasPrecision(18, 2);
        builder.Property(sl => sl.Description).HasMaxLength(255);
        builder.HasIndex(sl => new { sl.ShopId, sl.SupplierId, sl.CreatedAtUtc });
    }
}


