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

