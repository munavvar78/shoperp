using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Application.Services;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record SyncItemDto(
    Guid ClientEntityId,
    string EntityType,
    string Action,
    string PayloadJson,
    DateTime ClientTimestampUtc);

public record SyncBatchRequest(
    string DeviceId,
    Guid BatchId,
    List<SyncItemDto> Transactions);

public record SyncItemResult(
    Guid ClientEntityId,
    Guid? ServerEntityId,
    string Status,
    string? ErrorMessage,
    long ServerVersion);

public record OutOfSyncStockWarning(
    Guid ProductId,
    string ProductName,
    decimal GlobalRemainingStock);

public static class SyncEndpoints
{
    private static readonly JsonSerializerOptions CaseInsensitiveJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static RouteGroupBuilder MapSyncEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/sync")
            .WithTags("Offline Sync Engine")
            .RequireAuthorization()
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. POST /api/v1/sync/batch (Idempotent durable batch processor)
        group.MapPost("/batch", async (
            [FromBody] SyncBatchRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService,
            IGstCalculationService gstService) =>
        {
            if (string.IsNullOrWhiteSpace(request.DeviceId))
                return Results.BadRequest(new { Error = "DeviceId is required for sync tracking." });

            if (request.Transactions == null || request.Transactions.Count == 0)
                return Results.BadRequest(new { Error = "At least one sync transaction is required." });

            var shopId = tenantService.ShopId!.Value;
            var deviceId = request.DeviceId.Trim();

            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == shopId);
            if (shop == null)
                return Results.BadRequest(new { Error = "Shop not found." });

            // Batch-load existing SyncTransactions in ONE query (eliminates N+1 idempotency checks)
            var clientIds = request.Transactions.Select(t => t.ClientEntityId).Distinct().ToList();
            var existingSyncMap = await context.SyncTransactions
                .AsNoTracking()
                .Where(st => st.ShopId == shopId && st.DeviceId == deviceId && clientIds.Contains(st.ClientEntityId))
                .ToDictionaryAsync(st => st.ClientEntityId);

            var results = new List<SyncItemResult>();
            var stockWarnings = new List<OutOfSyncStockWarning>();
            long currentVersion = DateTime.UtcNow.Ticks;

            foreach (var item in request.Transactions)
            {
                if (existingSyncMap.TryGetValue(item.ClientEntityId, out var existingSync))
                {
                    results.Add(new SyncItemResult(
                        item.ClientEntityId,
                        existingSync.Id,
                        existingSync.Status.ToString(),
                        existingSync.ErrorMessage,
                        existingSync.ServerAppliedVersion));
                    continue;
                }

                if (item.EntityType.Equals("Sale", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var checkoutData = JsonSerializer.Deserialize<CheckoutRequest>(item.PayloadJson, CaseInsensitiveJson);

                        if (checkoutData == null || checkoutData.Items == null || checkoutData.Items.Count == 0)
                        {
                            await RecordSyncFailureAsync(context, shopId, deviceId, item, "Invalid sale payload", currentVersion, results);
                            continue;
                        }

                        if (checkoutData.BillDiscount < 0 || checkoutData.Items.Any(ci => ci.Quantity <= 0 || ci.DiscountAmount < 0 || (ci.UnitPrice.HasValue && ci.UnitPrice.Value < 0)))
                        {
                            await RecordSyncFailureAsync(context, shopId, deviceId, item, "Sale contains negative prices/discounts or non-positive quantities.", currentVersion, results);
                            continue;
                        }

                        var productIds = checkoutData.Items.Select(i => i.ProductId).Distinct().ToList();
                        var products = await context.Products
                            .Include(p => p.TaxRate)
                            .Where(p => productIds.Contains(p.Id) && p.IsActive)
                            .ToDictionaryAsync(p => p.Id);

                        var missingProductId = productIds.FirstOrDefault(pid => !products.ContainsKey(pid));
                        if (missingProductId != Guid.Empty)
                        {
                            await RecordSyncFailureAsync(context, shopId, deviceId, item, $"Product '{missingProductId}' not found or inactive.", currentVersion, results);
                            continue;
                        }

                        Customer? customer = null;
                        if (checkoutData.CustomerId.HasValue)
                        {
                            customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == checkoutData.CustomerId.Value && c.IsActive);
                            if (customer == null)
                            {
                                await RecordSyncFailureAsync(context, shopId, deviceId, item, $"Customer '{checkoutData.CustomerId.Value}' not found or inactive.", currentVersion, results);
                                continue;
                            }
                        }

                        // Check for multi-cashier stock conflicts before mutating
                        bool hasStockConflict = checkoutData.Items.Any(ci =>
                            products[ci.ProductId].CurrentStock < ci.Quantity && !shop.AllowNegativeStock);

                        if (hasStockConflict)
                        {
                            var conflictSync = new SyncTransaction
                            {
                                ShopId = shopId,
                                DeviceId = deviceId,
                                ClientEntityId = item.ClientEntityId,
                                EntityType = item.EntityType,
                                Action = item.Action,
                                PayloadJson = item.PayloadJson,
                                Status = SyncStatus.Conflict,
                                ErrorMessage = "Stock exhausted concurrently by another cashier during offline period.",
                                ServerAppliedVersion = currentVersion
                            };
                            context.SyncTransactions.Add(conflictSync);
                            await context.SaveChangesAsync();

                            results.Add(new SyncItemResult(
                                item.ClientEntityId,
                                null,
                                SyncStatus.Conflict.ToString(),
                                conflictSync.ErrorMessage,
                                currentVersion));
                            continue;
                        }

                        var gstInputs = checkoutData.Items.Select(ci =>
                        {
                            var prod = products[ci.ProductId];
                            return new GstItemInput(
                                prod.Id,
                                prod.Name,
                                prod.HsnCode,
                                ci.Quantity,
                                ci.UnitPrice ?? prod.SellingPrice,
                                ci.DiscountAmount,
                                prod.TaxRate?.RatePercentage ?? 0m,
                                prod.PurchasePrice);
                        }).ToList();

                        var customerStateCode = customer?.StateCode ?? shop.StateCode;
                        var gstResult = gstService.CalculateInvoice(
                            shop.StateCode,
                            customerStateCode,
                            gstInputs,
                            checkoutData.BillDiscount);

                        decimal totalPaid = checkoutData.Payments?.Sum(p => p.Amount) ?? 0m;
                        decimal balance = Math.Max(0m, gstResult.FinalPayableAmount - totalPaid);

                        if (balance > 0 && customer == null)
                        {
                            await RecordSyncFailureAsync(context, shopId, deviceId, item, "Offline credit (Udhar) sale requires a valid CustomerId.", currentVersion, results);
                            continue;
                        }

                        var paymentStatus = balance == 0m
                            ? PaymentStatus.Paid
                            : totalPaid > 0m
                                ? PaymentStatus.Partial
                                : PaymentStatus.Unpaid;

                        string invoiceNumber = $"{shop.InvoicePrefix}{shop.NextInvoiceNumber:D6}";
                        shop.NextInvoiceNumber++;

                        var idempotencyKey = string.IsNullOrWhiteSpace(checkoutData.IdempotencyKey)
                            ? $"SYNC-{deviceId}-{item.ClientEntityId}"
                            : checkoutData.IdempotencyKey.Trim();

                        var sale = new Sale
                        {
                            ShopId = shopId,
                            CustomerId = customer?.Id,
                            InvoiceNumber = invoiceNumber,
                            InvoiceType = checkoutData.InvoiceType,
                            SubTotal = gstResult.SubTotal,
                            DiscountAmount = gstResult.TotalDiscount,
                            TaxableAmount = gstResult.TaxableAmount,
                            CgstAmount = gstResult.TotalCgst,
                            SgstAmount = gstResult.TotalSgst,
                            IgstAmount = gstResult.TotalIgst,
                            TotalAmount = gstResult.FinalPayableAmount,
                            RoundOff = gstResult.RoundOff,
                            PaidAmount = totalPaid,
                            BalanceAmount = balance,
                            PaymentStatus = paymentStatus,
                            Status = SaleStatus.Completed,
                            IdempotencyKey = idempotencyKey,
                            Notes = checkoutData.Notes?.Trim()
                        };

                        var stockMovements = new List<StockMovement>();
                        foreach (var ci in checkoutData.Items)
                        {
                            var prod = products[ci.ProductId];
                            prod.DeductStock(ci.Quantity, shop.AllowNegativeStock);

                            if (prod.CurrentStock < 0)
                            {
                                stockWarnings.Add(new OutOfSyncStockWarning(
                                    prod.Id,
                                    prod.Name,
                                    prod.CurrentStock));
                            }

                            stockMovements.Add(new StockMovement
                            {
                                ShopId = shopId,
                                ProductId = prod.Id,
                                MovementType = StockMovementType.Sale,
                                Quantity = -ci.Quantity,
                                RemainingStockSnapshot = prod.CurrentStock,
                                UnitCost = prod.PurchasePrice,
                                ReferenceId = sale.Id,
                                Notes = $"Offline Batch Sync Sale {invoiceNumber}"
                            });
                        }

                        if (balance > 0 && customer != null)
                        {
                            customer.CurrentBalance += balance;
                            context.CustomerLedgerEntries.Add(new CustomerLedger
                            {
                                ShopId = shopId,
                                CustomerId = customer.Id,
                                DebitAmount = balance,
                                CreditAmount = 0m,
                                BalanceAfterTransaction = customer.CurrentBalance,
                                ReferenceId = sale.Id,
                                Description = $"Offline Credit Sale Invoice {invoiceNumber}"
                            });
                        }

                        foreach (var outItem in gstResult.Items)
                        {
                            sale.Items.Add(new SaleItem
                            {
                                ShopId = shopId,
                                ProductId = outItem.ProductId,
                                ProductName = outItem.ProductName,
                                HsnCode = outItem.HsnCode,
                                Quantity = outItem.Quantity,
                                UnitPrice = outItem.UnitPrice,
                                DiscountAmount = outItem.TotalDiscount,
                                TaxRatePercentage = outItem.TaxRatePercentage,
                                TaxAmount = outItem.TotalTaxAmount,
                                TotalAmount = outItem.LineTotal,
                                PurchaseCostPerUnit = outItem.PurchaseCostPerUnit
                            });
                        }

                        if (checkoutData.Payments != null)
                        {
                            foreach (var p in checkoutData.Payments)
                            {
                                sale.Payments.Add(new SalePayment
                                {
                                    ShopId = shopId,
                                    PaymentMode = p.PaymentMode,
                                    Amount = p.Amount,
                                    ReferenceTransactionNumber = p.ReferenceTransactionNumber?.Trim()
                                });
                            }
                        }

                        context.Sales.Add(sale);
                        context.StockMovements.AddRange(stockMovements);

                        var syncRecord = new SyncTransaction
                        {
                            ShopId = shopId,
                            DeviceId = deviceId,
                            ClientEntityId = item.ClientEntityId,
                            EntityType = item.EntityType,
                            Action = item.Action,
                            PayloadJson = item.PayloadJson,
                            Status = SyncStatus.Applied,
                            ServerAppliedVersion = currentVersion
                        };
                        context.SyncTransactions.Add(syncRecord);
                        await context.SaveChangesAsync();

                        results.Add(new SyncItemResult(
                            item.ClientEntityId,
                            sale.Id,
                            SyncStatus.Applied.ToString(),
                            null,
                            currentVersion));
                    }
                    catch (Exception ex)
                    {
                        await RecordSyncFailureAsync(context, shopId, deviceId, item, ex.Message, currentVersion, results);
                    }
                }
                else
                {
                    await RecordSyncFailureAsync(context, shopId, deviceId, item, $"Unsupported sync entity type '{item.EntityType}'.", currentVersion, results);
                }
            }

            return Results.Ok(new
            {
                request.BatchId,
                ServerTimestampUtc = DateTime.UtcNow,
                ServerAppliedVersion = currentVersion,
                Results = results,
                OutOfSyncStockWarnings = stockWarnings
            });
        }).RequireAuthorization("RequireBillingAccess");

        // 2. GET /api/v1/sync/pull (Paginated delta download for mobile local SQLite cache)
        group.MapGet("/pull", async (
            [FromQuery] DateTime? sinceUtc,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var filterDate = sinceUtc?.ToUniversalTime() ?? DateTime.MinValue;
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 200 : Math.Min(pageSize.Value, 500);

            var productsQuery = context.Products
                .AsNoTracking()
                .Include(pr => pr.TaxRate)
                .Include(pr => pr.Unit)
                .Where(pr => pr.UpdatedAtUtc >= filterDate || pr.CreatedAtUtc >= filterDate);

            var totalProducts = await productsQuery.CountAsync();
            var products = await productsQuery
                .OrderBy(pr => pr.UpdatedAtUtc ?? pr.CreatedAtUtc)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(pr => new
                {
                    pr.Id,
                    pr.Name,
                    pr.Sku,
                    pr.Barcode,
                    pr.SellingPrice,
                    pr.PurchasePrice,
                    pr.Mrp,
                    pr.CurrentStock,
                    pr.MinStockAlertLevel,
                    TaxRatePercentage = pr.TaxRate != null ? pr.TaxRate.RatePercentage : 0m,
                    UnitSymbol = pr.Unit != null ? pr.Unit.Symbol : "pcs",
                    pr.IsActive
                })
                .ToListAsync();

            var customersQuery = context.Customers
                .AsNoTracking()
                .Where(c => c.UpdatedAtUtc >= filterDate || c.CreatedAtUtc >= filterDate);

            var totalCustomers = await customersQuery.CountAsync();
            var customers = await customersQuery
                .OrderBy(c => c.UpdatedAtUtc ?? c.CreatedAtUtc)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.PhoneNumber,
                    c.CreditLimit,
                    c.CurrentBalance,
                    c.IsActive
                })
                .ToListAsync();

            return Results.Ok(new
            {
                ServerTimestampUtc = DateTime.UtcNow,
                Page = p,
                PageSize = size,
                TotalProducts = totalProducts,
                TotalCustomers = totalCustomers,
                HasMore = (p * size) < Math.Max(totalProducts, totalCustomers),
                Products = products,
                Customers = customers
            });
        });

        return group;
    }

    private static async Task RecordSyncFailureAsync(
        IApplicationDbContext context,
        Guid shopId,
        string deviceId,
        SyncItemDto item,
        string error,
        long version,
        List<SyncItemResult> results)
    {
        var failedRecord = new SyncTransaction
        {
            ShopId = shopId,
            DeviceId = deviceId,
            ClientEntityId = item.ClientEntityId,
            EntityType = item.EntityType,
            Action = item.Action,
            PayloadJson = item.PayloadJson,
            Status = SyncStatus.Rejected,
            ErrorMessage = error,
            ServerAppliedVersion = version
        };
        context.SyncTransactions.Add(failedRecord);
        await context.SaveChangesAsync();

        results.Add(new SyncItemResult(
            item.ClientEntityId,
            null,
            SyncStatus.Rejected.ToString(),
            error,
            version));
    }
}
