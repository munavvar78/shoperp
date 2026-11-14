using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
    public static RouteGroupBuilder MapSyncEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/sync").WithTags("Offline Sync Engine").RequireAuthorization();

        // 1. POST /api/v1/sync/batch (Idempotent durable batch processor)
        group.MapPost("/batch", async (
            [FromBody] SyncBatchRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService,
            IGstCalculationService gstService) =>
        {
            if (string.IsNullOrWhiteSpace(request.DeviceId))
                return Results.BadRequest(new { Error = "DeviceId is required for sync tracking." });

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            var shop = await context.Shops.FindAsync(shopId.Value);
            if (shop == null)
                return Results.BadRequest(new { Error = "Shop not found." });

            var results = new List<SyncItemResult>();
            var stockWarnings = new List<OutOfSyncStockWarning>();

            long currentVersion = DateTime.UtcNow.Ticks;

            foreach (var item in request.Transactions)
            {
                // IDEMPOTENCY CHECK: Has this device entity already been processed?
                var existingSync = await context.SyncTransactions
                    .FirstOrDefaultAsync(st => st.ShopId == shopId.Value &&
                                               st.DeviceId == request.DeviceId &&
                                               st.ClientEntityId == item.ClientEntityId);

                if (existingSync != null)
                {
                    results.Add(new SyncItemResult(
                        item.ClientEntityId,
                        existingSync.Id,
                        existingSync.Status.ToString(),
                        existingSync.ErrorMessage,
                        existingSync.ServerAppliedVersion));
                    continue;
                }

                // Process based on EntityType
                if (item.EntityType.Equals("Sale", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var checkoutData = JsonSerializer.Deserialize<CheckoutRequest>(item.PayloadJson, new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

                        if (checkoutData == null || checkoutData.Items == null || checkoutData.Items.Count == 0)
                        {
                            RecordSyncFailure(context, shopId.Value, request.DeviceId, item, "Invalid sale payload", currentVersion, results);
                            continue;
                        }

                        // Load products
                        var productIds = checkoutData.Items.Select(i => i.ProductId).Distinct().ToList();
                        var products = await context.Products
                            .Include(p => p.TaxRate)
                            .Where(p => productIds.Contains(p.Id) && p.IsActive)
                            .ToDictionaryAsync(p => p.Id);

                        // Check for multi-cashier stock conflicts
                        bool hasStockConflict = false;
                        foreach (var ci in checkoutData.Items)
                        {
                            if (products.TryGetValue(ci.ProductId, out var product))
                            {
                                if (product.CurrentStock < ci.Quantity && !shop.AllowNegativeStock)
                                {
                                    hasStockConflict = true;
                                    break;
                                }
                            }
                        }

                        if (hasStockConflict)
                        {
                            // Never silently overwrite! Flag conflict for manager review.
                            var conflictSync = new SyncTransaction
                            {
                                ShopId = shopId.Value,
                                DeviceId = request.DeviceId,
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

                        // Build GST Inputs
                        var gstInputs = new List<GstItemInput>();
                        foreach (var ci in checkoutData.Items)
                        {
                            var prod = products[ci.ProductId];
                            gstInputs.Add(new GstItemInput(
                                prod.Id,
                                prod.Name,
                                prod.HsnCode,
                                ci.Quantity,
                                ci.UnitPrice ?? prod.SellingPrice,
                                ci.DiscountAmount,
                                prod.TaxRate?.RatePercentage ?? 0m,
                                prod.PurchasePrice));
                        }

                        var gstResult = gstService.CalculateInvoice(
                            shop.StateCode,
                            shop.StateCode,
                            gstInputs,
                            checkoutData.BillDiscount);

                        // Deduct stock & create movements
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
                                ShopId = shopId.Value,
                                ProductId = prod.Id,
                                MovementType = StockMovementType.Sale,
                                Quantity = -ci.Quantity,
                                RemainingStockSnapshot = prod.CurrentStock,
                                UnitCost = prod.PurchasePrice,
                                Notes = "Offline Batch Sync Sale"
                            });
                        }

                        string invoiceNumber = $"{shop.InvoicePrefix}{shop.NextInvoiceNumber:D6}";
                        shop.NextInvoiceNumber++;

                        decimal totalPaid = checkoutData.Payments?.Sum(p => p.Amount) ?? 0m;
                        decimal balance = Math.Max(0m, gstResult.FinalPayableAmount - totalPaid);

                        var sale = new Sale
                        {
                            ShopId = shopId.Value,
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
                            PaymentStatus = balance == 0m ? PaymentStatus.Paid : PaymentStatus.Partial,
                            Status = SaleStatus.Completed,
                            IdempotencyKey = checkoutData.IdempotencyKey,
                            Notes = checkoutData.Notes
                        };

                        foreach (var outItem in gstResult.Items)
                        {
                            sale.Items.Add(new SaleItem
                            {
                                ShopId = shopId.Value,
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

                        context.Sales.Add(sale);
                        context.StockMovements.AddRange(stockMovements);

                        var syncRecord = new SyncTransaction
                        {
                            ShopId = shopId.Value,
                            DeviceId = request.DeviceId,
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
                        RecordSyncFailure(context, shopId.Value, request.DeviceId, item, ex.Message, currentVersion, results);
                    }
                }
                else
                {
                    // Generic entity sync success
                    var genericSync = new SyncTransaction
                    {
                        ShopId = shopId.Value,
                        DeviceId = request.DeviceId,
                        ClientEntityId = item.ClientEntityId,
                        EntityType = item.EntityType,
                        Action = item.Action,
                        PayloadJson = item.PayloadJson,
                        Status = SyncStatus.Applied,
                        ServerAppliedVersion = currentVersion
                    };
                    context.SyncTransactions.Add(genericSync);
                    await context.SaveChangesAsync();

                    results.Add(new SyncItemResult(
                        item.ClientEntityId,
                        genericSync.Id,
                        SyncStatus.Applied.ToString(),
                        null,
                        currentVersion));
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
        });

        // 2. GET /api/v1/sync/pull (Delta download for mobile local SQLite cache)
        group.MapGet("/pull", async (
            [FromQuery] DateTime? sinceUtc,
            IApplicationDbContext context) =>
        {
            var filterDate = sinceUtc?.ToUniversalTime() ?? DateTime.MinValue;

            var products = await context.Products
                .Include(p => p.TaxRate)
                .Include(p => p.Unit)
                .Where(p => p.UpdatedAtUtc >= filterDate || p.CreatedAtUtc >= filterDate)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Sku,
                    p.Barcode,
                    p.SellingPrice,
                    p.PurchasePrice,
                    p.Mrp,
                    p.CurrentStock,
                    p.MinStockAlertLevel,
                    TaxRatePercentage = p.TaxRate != null ? p.TaxRate.RatePercentage : 0m,
                    UnitSymbol = p.Unit != null ? p.Unit.Symbol : "pcs",
                    p.IsActive
                })
                .ToListAsync();

            var customers = await context.Customers
                .Where(c => c.UpdatedAtUtc >= filterDate || c.CreatedAtUtc >= filterDate)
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
                Products = products,
                Customers = customers
            });
        });

        return group;
    }

    private static void RecordSyncFailure(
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
        results.Add(new SyncItemResult(
            item.ClientEntityId,
            null,
            SyncStatus.Rejected.ToString(),
            error,
            version));
    }
}

