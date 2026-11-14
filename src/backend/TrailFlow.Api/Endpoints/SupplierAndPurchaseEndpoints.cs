using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record CreateSupplierRequest(
    string Name,
    string? CompanyName,
    string PhoneNumber,
    string? Email,
    string? Address,
    string? Gstin,
    string? StateCode);

public record UpdateSupplierRequest(
    string Name,
    string? CompanyName,
    string PhoneNumber,
    string? Email,
    string? Address,
    string? Gstin,
    string? StateCode);

public record PurchaseItemInput(
    Guid ProductId,
    decimal Quantity,
    decimal UnitCost,
    decimal TaxRatePercentage);

public record PurchasePaymentInput(
    PaymentMode PaymentMode,
    decimal Amount,
    string? ReferenceTransactionNumber);

public record CreatePurchaseRequest(
    Guid SupplierId,
    string PurchaseBillNumber,
    DateTime? PurchaseDate,
    List<PurchaseItemInput> Items,
    List<PurchasePaymentInput> Payments,
    string? Notes);

public record RecordSupplierDisbursementRequest(
    decimal Amount,
    PaymentMode PaymentMode,
    string? ReferenceNumber,
    string? Notes);

public record PurchaseReturnItemInput(Guid ProductId, decimal Quantity, decimal UnitCost);
public record PurchaseReturnRequest(List<PurchaseReturnItemInput> Items, string? Reason);

public static class SupplierAndPurchaseEndpoints
{
    public static RouteGroupBuilder MapSupplierAndPurchaseEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1").WithTags("Suppliers & Purchases").RequireAuthorization();

        // 1. GET /api/v1/suppliers
        group.MapGet("/suppliers", async (
            [FromQuery] string? search,
            [FromQuery] bool? hasOutstandingBalance,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 20 : Math.Min(pageSize, 100);

            var query = context.Suppliers.Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(sup => sup.Name.ToLower().Contains(s) || (sup.CompanyName != null && sup.CompanyName.ToLower().Contains(s)) || sup.PhoneNumber.Contains(s));
            }

            if (hasOutstandingBalance == true)
            {
                query = query.Where(sup => sup.CurrentBalance > 0);
            }

            var total = await query.CountAsync();
            var suppliers = await query
                .OrderByDescending(sup => sup.CurrentBalance)
                .ThenBy(sup => sup.Name)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(sup => new
                {
                    sup.Id,
                    sup.Name,
                    sup.CompanyName,
                    sup.PhoneNumber,
                    sup.Email,
                    sup.Address,
                    sup.Gstin,
                    sup.CurrentBalance
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = suppliers });
        });

        // 2. GET /api/v1/suppliers/{id}
        group.MapGet("/suppliers/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var supplier = await context.Suppliers
                .Include(s => s.LedgerEntries.OrderByDescending(l => l.CreatedAtUtc).Take(15))
                .FirstOrDefaultAsync(s => s.Id == id && s.IsActive);

            if (supplier == null)
                return Results.NotFound(new { Error = "Supplier not found." });

            return Results.Ok(new
            {
                supplier.Id,
                supplier.Name,
                supplier.CompanyName,
                supplier.PhoneNumber,
                supplier.Email,
                supplier.Address,
                supplier.Gstin,
                supplier.CurrentBalance,
                RecentLedger = supplier.LedgerEntries.Select(l => new
                {
                    l.Id,
                    l.CreditAmount,
                    l.DebitAmount,
                    l.BalanceAfterTransaction,
                    l.Description,
                    l.CreatedAtUtc
                })
            });
        });

        // 3. POST /api/v1/suppliers
        group.MapPost("/suppliers", async (
            [FromBody] CreateSupplierRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Supplier name is required." });

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            var supplier = new Supplier
            {
                ShopId = shopId.Value,
                Name = request.Name.Trim(),
                CompanyName = request.CompanyName?.Trim(),
                PhoneNumber = request.PhoneNumber.Trim(),
                Email = request.Email?.Trim(),
                Address = request.Address?.Trim(),
                Gstin = request.Gstin?.Trim().ToUpperInvariant(),
                StateCode = request.StateCode?.Trim(),
                CurrentBalance = 0m,
                IsActive = true
            };

            context.Suppliers.Add(supplier);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/suppliers/{supplier.Id}", new
            {
                supplier.Id,
                supplier.Name,
                supplier.CompanyName,
                supplier.CurrentBalance
            });
        });

        // 4. POST /api/v1/purchases (Receive Purchase Bill & Update Stock)
        group.MapPost("/purchases", async (
            [FromBody] CreatePurchaseRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.PurchaseBillNumber))
                return Results.BadRequest(new { Error = "Purchase bill number is required." });

            if (request.Items == null || request.Items.Count == 0)
                return Results.BadRequest(new { Error = "At least one purchase item is required." });

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            var supplier = await context.Suppliers.FirstOrDefaultAsync(s => s.Id == request.SupplierId && s.IsActive);
            if (supplier == null)
                return Results.BadRequest(new { Error = "Supplier not found." });

            var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products
                .Where(p => productIds.Contains(p.Id) && p.IsActive)
                .ToDictionaryAsync(p => p.Id);

            decimal subTotal = 0m;
            decimal totalTax = 0m;
            var purchaseItems = new List<PurchaseItem>();
            var stockMovements = new List<StockMovement>();

            foreach (var item in request.Items)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                    return Results.BadRequest(new { Error = $"Product '{item.ProductId}' not found or inactive." });

                if (item.Quantity <= 0)
                    return Results.BadRequest(new { Error = $"Invalid quantity '{item.Quantity}'." });

                decimal lineSubTotal = item.Quantity * item.UnitCost;
                decimal lineTax = lineSubTotal * (item.TaxRatePercentage / 100m);
                decimal lineTotal = lineSubTotal + lineTax;

                subTotal += lineSubTotal;
                totalTax += lineTax;

                // ATOMIC STOCK INCREMENT & PURCHASE PRICE UPDATE
                product.AddStock(item.Quantity);
                product.PurchasePrice = item.UnitCost; // Keep cost updated for P&L calculations!

                stockMovements.Add(new StockMovement
                {
                    ShopId = shopId.Value,
                    ProductId = product.Id,
                    MovementType = StockMovementType.Purchase,
                    Quantity = item.Quantity,
                    RemainingStockSnapshot = product.CurrentStock,
                    UnitCost = item.UnitCost,
                    Notes = $"Purchase Bill #{request.PurchaseBillNumber}"
                });

                purchaseItems.Add(new PurchaseItem
                {
                    ShopId = shopId.Value,
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    UnitCost = item.UnitCost,
                    TaxRatePercentage = item.TaxRatePercentage,
                    TaxAmount = lineTax,
                    TotalAmount = lineTotal
                });
            }

            decimal totalAmount = subTotal + totalTax;
            decimal paidAmount = request.Payments?.Sum(p => p.Amount) ?? 0m;
            decimal balanceAmount = Math.Max(0m, totalAmount - paidAmount);

            var paymentStatus = balanceAmount == 0m
                ? PaymentStatus.Paid
                : paidAmount > 0m
                    ? PaymentStatus.Partial
                    : PaymentStatus.Unpaid;

            // If purchase was partially or fully on credit, record supplier ledger entry
            if (balanceAmount > 0)
            {
                supplier.CurrentBalance += balanceAmount;
                var supplierLedger = new SupplierLedger
                {
                    ShopId = shopId.Value,
                    SupplierId = supplier.Id,
                    CreditAmount = balanceAmount, // Payable increases
                    DebitAmount = 0m,
                    BalanceAfterTransaction = supplier.CurrentBalance,
                    Description = $"Credit Purchase Bill #{request.PurchaseBillNumber}"
                };
                context.SupplierLedgerEntries.Add(supplierLedger);
            }

            var purchase = new Purchase
            {
                ShopId = shopId.Value,
                SupplierId = supplier.Id,
                PurchaseBillNumber = request.PurchaseBillNumber.Trim(),
                PurchaseDate = request.PurchaseDate ?? DateTime.UtcNow,
                SubTotal = subTotal,
                TaxAmount = totalTax,
                TotalAmount = totalAmount,
                PaidAmount = paidAmount,
                BalanceAmount = balanceAmount,
                PaymentStatus = paymentStatus,
                Notes = request.Notes,
                Items = purchaseItems
            };

            if (request.Payments != null)
            {
                foreach (var p in request.Payments)
                {
                    purchase.Payments.Add(new PurchasePayment
                    {
                        ShopId = shopId.Value,
                        PaymentMode = p.PaymentMode,
                        Amount = p.Amount,
                        ReferenceTransactionNumber = p.ReferenceTransactionNumber
                    });
                }
            }

            context.Purchases.Add(purchase);
            context.StockMovements.AddRange(stockMovements);
            await context.SaveChangesAsync();

            foreach (var sm in stockMovements)
            {
                sm.ReferenceId = purchase.Id;
            }
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/purchases/{purchase.Id}", new
            {
                purchase.Id,
                purchase.PurchaseBillNumber,
                purchase.TotalAmount,
                purchase.PaidAmount,
                purchase.BalanceAmount,
                purchase.PaymentStatus
            });
        });

        // 5. GET /api/v1/purchases
        group.MapGet("/purchases", async (
            [FromQuery] Guid? supplierId,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 20 : Math.Min(pageSize, 100);

            var query = context.Purchases.Include(pr => pr.Supplier).AsQueryable();

            if (supplierId.HasValue)
            {
                query = query.Where(pr => pr.SupplierId == supplierId.Value);
            }

            var total = await query.CountAsync();
            var purchases = await query
                .OrderByDescending(pr => pr.PurchaseDate)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(pr => new
                {
                    pr.Id,
                    pr.PurchaseBillNumber,
                    SupplierName = pr.Supplier != null ? pr.Supplier.Name : "Unknown Supplier",
                    pr.TotalAmount,
                    pr.PaidAmount,
                    pr.BalanceAmount,
                    PaymentStatus = pr.PaymentStatus.ToString(),
                    pr.PurchaseDate
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = purchases });
        });

        // 6. POST /api/v1/suppliers/{id}/payments (Disburse payment to supplier)
        group.MapPost("/suppliers/{id:guid}/payments", async (
            Guid id,
            [FromBody] RecordSupplierDisbursementRequest request,
            IApplicationDbContext context) =>
        {
            if (request.Amount <= 0)
                return Results.BadRequest(new { Error = "Disbursement amount must be greater than zero." });

            var supplier = await context.Suppliers.FirstOrDefaultAsync(s => s.Id == id && s.IsActive);
            if (supplier == null)
                return Results.NotFound(new { Error = "Supplier not found." });

            supplier.CurrentBalance = Math.Max(0m, supplier.CurrentBalance - request.Amount);

            var ledgerEntry = new SupplierLedger
            {
                ShopId = supplier.ShopId,
                SupplierId = supplier.Id,
                DebitAmount = request.Amount, // Payable decreases
                CreditAmount = 0m,
                BalanceAfterTransaction = supplier.CurrentBalance,
                Description = $"Disbursement via {request.PaymentMode}. Ref: {request.ReferenceNumber ?? "N/A"}. {request.Notes}".Trim()
            };

            context.SupplierLedgerEntries.Add(ledgerEntry);
            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                supplier.Id,
                supplier.Name,
                DisbursedAmount = request.Amount,
                RemainingPayable = supplier.CurrentBalance,
                LedgerId = ledgerEntry.Id
            });
        });

        // 7. GET /api/v1/suppliers/{id}/ledger
        group.MapGet("/suppliers/{id:guid}/ledger", async (
            Guid id,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 25 : Math.Min(pageSize, 100);

            var query = context.SupplierLedgerEntries.Where(l => l.SupplierId == id);
            var total = await query.CountAsync();
            var entries = await query
                .OrderByDescending(l => l.CreatedAtUtc)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(l => new
                {
                    l.Id,
                    l.CreditAmount,
                    l.DebitAmount,
                    l.BalanceAfterTransaction,
                    l.Description,
                    l.CreatedAtUtc
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = entries });
        });

        return group;
    }
}

