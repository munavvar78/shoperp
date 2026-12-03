using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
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
        var group = routes.MapGroup("/api/v1")
            .WithTags("Suppliers & Purchases")
            .RequireAuthorization("RequireInventoryAccess")
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. GET /api/v1/suppliers
        group.MapGet("/suppliers", async (
            [FromQuery] string? search,
            [FromQuery] bool? hasOutstandingBalance,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 20 : Math.Min(pageSize.Value, 100);

            var query = context.Suppliers.AsNoTracking().Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(sup => sup.Name.ToLower().Contains(s) ||
                                           (sup.CompanyName != null && sup.CompanyName.ToLower().Contains(s)) ||
                                           sup.PhoneNumber.Contains(s));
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
                    sup.StateCode,
                    sup.CurrentBalance
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = suppliers });
        });

        // 2. GET /api/v1/suppliers/{id}
        group.MapGet("/suppliers/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var supplier = await context.Suppliers
                .AsNoTracking()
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
                supplier.StateCode,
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

            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid supplier phone number is required." });

            var shopId = tenantService.ShopId!.Value;

            var supplier = new Supplier
            {
                ShopId = shopId,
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

        // 4. PUT /api/v1/suppliers/{id}
        group.MapPut("/suppliers/{id:guid}", async (
            Guid id,
            [FromBody] UpdateSupplierRequest request,
            IApplicationDbContext context) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Supplier name is required." });

            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid supplier phone number is required." });

            var supplier = await context.Suppliers.FirstOrDefaultAsync(s => s.Id == id && s.IsActive);
            if (supplier == null)
                return Results.NotFound(new { Error = "Supplier not found." });

            supplier.Name = request.Name.Trim();
            supplier.CompanyName = request.CompanyName?.Trim();
            supplier.PhoneNumber = request.PhoneNumber.Trim();
            supplier.Email = request.Email?.Trim();
            supplier.Address = request.Address?.Trim();
            supplier.Gstin = request.Gstin?.Trim().ToUpperInvariant();
            supplier.StateCode = request.StateCode?.Trim();

            await context.SaveChangesAsync();
            return Results.Ok(new { supplier.Id, supplier.Name, supplier.CompanyName, supplier.CurrentBalance });
        });

        // 5. DELETE /api/v1/suppliers/{id} (Manager / Owner only)
        group.MapDelete("/suppliers/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var supplier = await context.Suppliers.FirstOrDefaultAsync(s => s.Id == id && s.IsActive);
            if (supplier == null)
                return Results.NotFound(new { Error = "Supplier not found." });

            if (supplier.CurrentBalance > 0)
                return Results.BadRequest(new { Error = $"Cannot archive supplier with outstanding payable balance of Rs. {supplier.CurrentBalance:N2}." });

            supplier.IsActive = false;
            await context.SaveChangesAsync();
            return Results.Ok(new { Message = "Supplier archived successfully." });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 6. POST /api/v1/purchases (Atomic Purchase Ingestion + Weighted Average Cost)
        group.MapPost("/purchases", async (
            [FromBody] CreatePurchaseRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.PurchaseBillNumber))
                return Results.BadRequest(new { Error = "Purchase bill number is required." });

            if (request.Items == null || request.Items.Count == 0)
                return Results.BadRequest(new { Error = "At least one purchase item is required." });

            if (request.Payments != null && request.Payments.Any(p => p.Amount <= 0))
                return Results.BadRequest(new { Error = "Payment amounts must be greater than zero." });

            var shopId = tenantService.ShopId!.Value;
            var billNumber = request.PurchaseBillNumber.Trim();

            // Prevent duplicate supplier bill ingestion
            var duplicateBill = await context.Purchases
                .AsNoTracking()
                .AnyAsync(p => p.SupplierId == request.SupplierId && p.PurchaseBillNumber == billNumber);

            if (duplicateBill)
                return Results.Conflict(new { Error = $"Purchase bill '{billNumber}' has already been recorded for this supplier." });

            await using var transaction = context.Database.IsRelational()
                ? await context.Database.BeginTransactionAsync()
                : null;

            var supplier = await context.Suppliers.FirstOrDefaultAsync(s => s.Id == request.SupplierId && s.IsActive);
            if (supplier == null)
                return Results.BadRequest(new { Error = "Supplier not found." });

            var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products
                .Where(p => productIds.Contains(p.Id) && p.IsActive)
                .ToDictionaryAsync(p => p.Id);

            // Validate all lines before mutating any state
            foreach (var item in request.Items)
            {
                if (!products.ContainsKey(item.ProductId))
                    return Results.BadRequest(new { Error = $"Product '{item.ProductId}' not found or inactive." });

                if (item.Quantity <= 0)
                    return Results.BadRequest(new { Error = $"Invalid quantity '{item.Quantity}'." });

                if (item.UnitCost < 0)
                    return Results.BadRequest(new { Error = $"Unit cost cannot be negative." });

                if (item.TaxRatePercentage < 0 || item.TaxRatePercentage > 100)
                    return Results.BadRequest(new { Error = $"Invalid tax rate '{item.TaxRatePercentage}'." });
            }

            var purchase = new Purchase
            {
                ShopId = shopId,
                SupplierId = supplier.Id,
                PurchaseBillNumber = billNumber,
                PurchaseDate = request.PurchaseDate?.ToUniversalTime() ?? DateTime.UtcNow,
                Notes = request.Notes?.Trim()
            };

            decimal subTotal = 0m;
            decimal totalTax = 0m;
            var stockMovements = new List<StockMovement>();

            foreach (var item in request.Items)
            {
                var product = products[item.ProductId];

                decimal lineSubTotal = Math.Round(item.Quantity * item.UnitCost, 2, MidpointRounding.AwayFromZero);
                decimal lineTax = Math.Round(lineSubTotal * (item.TaxRatePercentage / 100m), 2, MidpointRounding.AwayFromZero);
                decimal lineTotal = lineSubTotal + lineTax;

                subTotal += lineSubTotal;
                totalTax += lineTax;

                // Weighted Average Cost (WAC) calculation before stock increment
                decimal existingPositiveStock = Math.Max(0m, product.CurrentStock);
                decimal totalStockAfter = existingPositiveStock + item.Quantity;
                if (totalStockAfter > 0)
                {
                    decimal weightedCost = ((existingPositiveStock * product.PurchasePrice) + (item.Quantity * item.UnitCost)) / totalStockAfter;
                    product.PurchasePrice = Math.Round(weightedCost, 2, MidpointRounding.AwayFromZero);
                }
                else
                {
                    product.PurchasePrice = item.UnitCost;
                }

                product.AddStock(item.Quantity);

                stockMovements.Add(new StockMovement
                {
                    ShopId = shopId,
                    ProductId = product.Id,
                    MovementType = StockMovementType.Purchase,
                    Quantity = item.Quantity,
                    RemainingStockSnapshot = product.CurrentStock,
                    UnitCost = item.UnitCost,
                    ReferenceId = purchase.Id,
                    Notes = $"Purchase Bill #{billNumber}"
                });

                purchase.Items.Add(new PurchaseItem
                {
                    ShopId = shopId,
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

            purchase.SubTotal = subTotal;
            purchase.TaxAmount = totalTax;
            purchase.TotalAmount = totalAmount;
            purchase.PaidAmount = paidAmount;
            purchase.BalanceAmount = balanceAmount;
            purchase.PaymentStatus = paymentStatus;

            if (balanceAmount > 0)
            {
                supplier.CurrentBalance += balanceAmount;
                context.SupplierLedgerEntries.Add(new SupplierLedger
                {
                    ShopId = shopId,
                    SupplierId = supplier.Id,
                    CreditAmount = balanceAmount,
                    DebitAmount = 0m,
                    BalanceAfterTransaction = supplier.CurrentBalance,
                    ReferenceId = purchase.Id,
                    Description = $"Credit Purchase Bill #{billNumber}"
                });
            }

            if (request.Payments != null)
            {
                foreach (var p in request.Payments)
                {
                    purchase.Payments.Add(new PurchasePayment
                    {
                        ShopId = shopId,
                        PaymentMode = p.PaymentMode,
                        Amount = p.Amount,
                        ReferenceTransactionNumber = p.ReferenceTransactionNumber?.Trim()
                    });
                }
            }

            context.Purchases.Add(purchase);
            context.StockMovements.AddRange(stockMovements);
            await context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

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

        // 7. GET /api/v1/purchases
        group.MapGet("/purchases", async (
            [FromQuery] Guid? supplierId,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 20 : Math.Min(pageSize.Value, 100);

            var query = context.Purchases.AsNoTracking().Include(pr => pr.Supplier).AsQueryable();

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

        // 8. GET /api/v1/purchases/{id}
        group.MapGet("/purchases/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var purchase = await context.Purchases
                .AsNoTracking()
                .Include(pr => pr.Supplier)
                .Include(pr => pr.Items)
                    .ThenInclude(i => i.Product)
                .Include(pr => pr.Payments)
                .FirstOrDefaultAsync(pr => pr.Id == id);

            if (purchase == null)
                return Results.NotFound(new { Error = "Purchase not found." });

            return Results.Ok(new
            {
                purchase.Id,
                purchase.PurchaseBillNumber,
                purchase.PurchaseDate,
                SupplierId = purchase.SupplierId,
                SupplierName = purchase.Supplier?.Name,
                purchase.SubTotal,
                purchase.TaxAmount,
                purchase.TotalAmount,
                purchase.PaidAmount,
                purchase.BalanceAmount,
                PaymentStatus = purchase.PaymentStatus.ToString(),
                purchase.Notes,
                Items = purchase.Items.Select(i => new
                {
                    i.Id,
                    i.ProductId,
                    ProductName = i.Product?.Name,
                    i.Quantity,
                    i.UnitCost,
                    i.TaxRatePercentage,
                    i.TaxAmount,
                    i.TotalAmount
                }),
                Payments = purchase.Payments.Select(p => new
                {
                    PaymentMode = p.PaymentMode.ToString(),
                    p.Amount,
                    p.ReferenceTransactionNumber
                })
            });
        });

        // 9. POST /api/v1/purchases/{id}/return (Purchase Return / Debit Note — Manager / Owner)
        group.MapPost("/purchases/{id:guid}/return", async (
            Guid id,
            [FromBody] PurchaseReturnRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (request.Items == null || request.Items.Count == 0)
                return Results.BadRequest(new { Error = "At least one return item is required." });

            await using var transaction = context.Database.IsRelational()
                ? await context.Database.BeginTransactionAsync()
                : null;

            var purchase = await context.Purchases
                .Include(pr => pr.Supplier)
                .Include(pr => pr.Items)
                .Include(pr => pr.Returns)
                    .ThenInclude(r => r.Items)
                .FirstOrDefaultAsync(pr => pr.Id == id);

            if (purchase == null)
                return Results.NotFound(new { Error = "Purchase not found." });

            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == purchase.ShopId);
            bool allowNegative = shop?.AllowNegativeStock ?? false;

            var purchasedQtyByProduct = purchase.Items
                .GroupBy(i => i.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            var alreadyReturnedByProduct = purchase.Returns
                .SelectMany(r => r.Items)
                .GroupBy(ri => ri.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            decimal totalRefund = 0m;
            var returnItems = new List<PurchaseReturnItem>();
            var stockMovements = new List<StockMovement>();
            var batchQtyTracker = new Dictionary<Guid, decimal>();

            foreach (var rItem in request.Items)
            {
                if (!purchasedQtyByProduct.TryGetValue(rItem.ProductId, out var purchasedQty))
                    return Results.BadRequest(new { Error = $"Product '{rItem.ProductId}' was not in original purchase bill." });

                if (rItem.Quantity <= 0 || rItem.UnitCost < 0)
                    return Results.BadRequest(new { Error = "Return quantity must be positive and unit cost non-negative." });

                var prevReturned = alreadyReturnedByProduct.GetValueOrDefault(rItem.ProductId, 0m);
                var currentBatch = batchQtyTracker.GetValueOrDefault(rItem.ProductId, 0m);
                var remaining = purchasedQty - prevReturned - currentBatch;

                if (rItem.Quantity > remaining)
                    return Results.BadRequest(new { Error = $"Return quantity '{rItem.Quantity}' exceeds remaining returnable quantity '{remaining}'." });

                batchQtyTracker[rItem.ProductId] = currentBatch + rItem.Quantity;

                decimal lineTotal = Math.Round(rItem.Quantity * rItem.UnitCost, 2, MidpointRounding.AwayFromZero);
                totalRefund += lineTotal;

                returnItems.Add(new PurchaseReturnItem
                {
                    ShopId = purchase.ShopId,
                    ProductId = rItem.ProductId,
                    Quantity = rItem.Quantity,
                    UnitCost = rItem.UnitCost,
                    TotalAmount = lineTotal
                });

                if (products.TryGetValue(rItem.ProductId, out var product))
                {
                    product.DeductStock(rItem.Quantity, allowNegative);
                    stockMovements.Add(new StockMovement
                    {
                        ShopId = purchase.ShopId,
                        ProductId = product.Id,
                        MovementType = StockMovementType.PurchaseReturn,
                        Quantity = -rItem.Quantity,
                        RemainingStockSnapshot = product.CurrentStock,
                        UnitCost = rItem.UnitCost,
                        ReferenceId = purchase.Id,
                        Notes = $"Purchase Return for Bill #{purchase.PurchaseBillNumber}"
                    });
                }
            }

            var debitNoteNumber = $"DN-{purchase.PurchaseBillNumber}-{purchase.Returns.Count + 1:D2}";
            var purchaseReturn = new PurchaseReturn
            {
                ShopId = purchase.ShopId,
                PurchaseId = purchase.Id,
                DebitNoteNumber = debitNoteNumber,
                RefundAmount = totalRefund,
                Reason = request.Reason?.Trim(),
                Items = returnItems
            };

            if (purchase.Supplier != null && purchase.Supplier.CurrentBalance > 0)
            {
                decimal payableReduction = Math.Min(purchase.Supplier.CurrentBalance, totalRefund);
                purchase.Supplier.CurrentBalance -= payableReduction;
                purchase.BalanceAmount = Math.Max(0m, purchase.BalanceAmount - payableReduction);
                if (purchase.BalanceAmount == 0m)
                    purchase.PaymentStatus = PaymentStatus.Paid;

                context.SupplierLedgerEntries.Add(new SupplierLedger
                {
                    ShopId = purchase.ShopId,
                    SupplierId = purchase.Supplier.Id,
                    CreditAmount = 0m,
                    DebitAmount = payableReduction,
                    BalanceAfterTransaction = purchase.Supplier.CurrentBalance,
                    ReferenceId = purchase.Id,
                    Description = $"Debit Note {debitNoteNumber} against Bill #{purchase.PurchaseBillNumber}"
                });
            }

            context.PurchaseReturns.Add(purchaseReturn);
            context.StockMovements.AddRange(stockMovements);
            context.AuditLogs.Add(new AuditLog
            {
                ShopId = purchase.ShopId,
                UserId = tenantService.UserId,
                Action = "PURCHASE_RETURN_PROCESSED",
                EntityName = nameof(PurchaseReturn),
                EntityId = purchaseReturn.Id,
                NewValuesJson = JsonSerializer.Serialize(new { purchase.PurchaseBillNumber, debitNoteNumber, totalRefund })
            });

            await context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            return Results.Ok(new
            {
                purchaseReturn.Id,
                purchaseReturn.DebitNoteNumber,
                purchaseReturn.RefundAmount
            });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 10. POST /api/v1/suppliers/{id}/payments (Disburse payment to supplier — Manager / Owner)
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

            if (supplier.CurrentBalance <= 0)
                return Results.BadRequest(new { Error = "Supplier has no outstanding payable balance." });

            if (request.Amount > supplier.CurrentBalance)
                return Results.BadRequest(new { Error = $"Disbursement amount Rs. {request.Amount:N2} exceeds payable balance of Rs. {supplier.CurrentBalance:N2}." });

            supplier.CurrentBalance -= request.Amount;

            var ledgerEntry = new SupplierLedger
            {
                ShopId = supplier.ShopId,
                SupplierId = supplier.Id,
                DebitAmount = request.Amount,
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
        }).RequireAuthorization("RequireManagerOrAbove");

        // 11. GET /api/v1/suppliers/{id}/ledger
        group.MapGet("/suppliers/{id:guid}/ledger", async (
            Guid id,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var exists = await context.Suppliers.AsNoTracking().AnyAsync(s => s.Id == id);
            if (!exists)
                return Results.NotFound(new { Error = "Supplier not found." });

            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 25 : Math.Min(pageSize.Value, 100);

            var query = context.SupplierLedgerEntries.AsNoTracking().Where(l => l.SupplierId == id);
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
