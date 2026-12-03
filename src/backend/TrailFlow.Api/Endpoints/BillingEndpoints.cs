using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Application.Services;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record CheckoutItemRequest(
    Guid ProductId,
    decimal Quantity,
    decimal? UnitPrice,
    decimal DiscountAmount);

public record CheckoutPaymentRequest(
    PaymentMode PaymentMode,
    decimal Amount,
    string? ReferenceTransactionNumber);

public record CheckoutRequest(
    string IdempotencyKey,
    Guid? CustomerId,
    InvoiceType InvoiceType,
    List<CheckoutItemRequest> Items,
    decimal BillDiscount,
    List<CheckoutPaymentRequest> Payments,
    string? Notes);

public record ReturnItemRequest(Guid ProductId, decimal Quantity, bool IsRestocked);
public record SaleReturnRequest(List<ReturnItemRequest> Items, string? Reason);
public record CancelSaleRequest(string? Reason);

public static class BillingEndpoints
{
    public static RouteGroupBuilder MapBillingEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/sales")
            .WithTags("Billing & POS")
            .RequireAuthorization("RequireBillingAccess")
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. POST /api/v1/sales/checkout (Atomic idempotent invoice creation)
        group.MapPost("/checkout", async (
            [FromBody] CheckoutRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService,
            IGstCalculationService gstService) =>
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
                return Results.BadRequest(new { Error = "Idempotency key is required to prevent double billing." });

            if (request.Items == null || request.Items.Count == 0)
                return Results.BadRequest(new { Error = "At least one item is required in the cart." });

            if (request.BillDiscount < 0)
                return Results.BadRequest(new { Error = "Bill discount cannot be negative." });

            if (request.Payments != null && request.Payments.Any(p => p.Amount <= 0))
                return Results.BadRequest(new { Error = "Payment amounts must be greater than zero." });

            var shopId = tenantService.ShopId!.Value;
            var idempotencyKey = request.IdempotencyKey.Trim();

            // IDEMPOTENCY CHECK: Return existing invoice if already processed
            var existingSale = await context.Sales
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IdempotencyKey == idempotencyKey);

            if (existingSale != null)
            {
                return Results.Ok(new
                {
                    existingSale.Id,
                    existingSale.InvoiceNumber,
                    existingSale.TotalAmount,
                    existingSale.PaidAmount,
                    existingSale.BalanceAmount,
                    existingSale.PaymentStatus,
                    IsDuplicateSubmission = true
                });
            }

            await using var transaction = context.Database.IsRelational()
                ? await context.Database.BeginTransactionAsync()
                : null;

            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == shopId);
            if (shop == null)
                return Results.BadRequest(new { Error = "Shop not found." });

            Customer? customer = null;
            if (request.CustomerId.HasValue)
            {
                customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value && c.IsActive);
                if (customer == null)
                    return Results.BadRequest(new { Error = "Specified customer not found." });
            }

            // Load products in one query
            var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products
                .Include(p => p.TaxRate)
                .Where(p => productIds.Contains(p.Id) && p.IsActive)
                .ToDictionaryAsync(p => p.Id);

            // Prepare GST calculation input & validate prices/discounts
            var gstInputs = new List<GstItemInput>();
            foreach (var item in request.Items)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                    return Results.BadRequest(new { Error = $"Product '{item.ProductId}' not found or inactive." });

                if (item.Quantity <= 0)
                    return Results.BadRequest(new { Error = $"Invalid quantity '{item.Quantity}' for product '{product.Name}'." });

                decimal unitPrice = item.UnitPrice ?? product.SellingPrice;
                if (unitPrice < 0)
                    return Results.BadRequest(new { Error = $"Unit price cannot be negative for product '{product.Name}'." });

                if (item.DiscountAmount < 0)
                    return Results.BadRequest(new { Error = $"Discount cannot be negative for product '{product.Name}'." });

                decimal lineGross = item.Quantity * unitPrice;
                if (item.DiscountAmount > lineGross)
                    return Results.BadRequest(new { Error = $"Item discount exceeds line total for product '{product.Name}'." });

                decimal taxRate = product.TaxRate?.RatePercentage ?? 0m;

                gstInputs.Add(new GstItemInput(
                    product.Id,
                    product.Name,
                    product.HsnCode,
                    item.Quantity,
                    unitPrice,
                    item.DiscountAmount,
                    taxRate,
                    product.PurchasePrice));
            }

            // Execute GST math (intra-state vs. inter-state)
            var customerStateCode = customer?.StateCode ?? shop.StateCode;
            var gstResult = gstService.CalculateInvoice(
                shop.StateCode,
                customerStateCode,
                gstInputs,
                request.BillDiscount);

            // Compute Payments & Udhar before mutating state
            decimal totalPaid = request.Payments?.Sum(p => p.Amount) ?? 0m;
            decimal balance = Math.Max(0m, gstResult.FinalPayableAmount - totalPaid);

            var paymentStatus = balance == 0m
                ? PaymentStatus.Paid
                : totalPaid > 0m
                    ? PaymentStatus.Partial
                    : PaymentStatus.Unpaid;

            if (balance > 0)
            {
                if (customer == null)
                    return Results.BadRequest(new { Error = "Credit (Udhar) sale requires selecting or creating a customer." });

                if (customer.CreditLimit > 0 && (customer.CurrentBalance + balance) > customer.CreditLimit)
                {
                    return Results.BadRequest(new
                    {
                        Error = $"Credit limit exceeded for '{customer.Name}'. Limit: Rs. {customer.CreditLimit:N2}, Current Balance: Rs. {customer.CurrentBalance:N2}, Requested Credit: Rs. {balance:N2}."
                    });
                }
            }

            // Generate Sequential Invoice Number
            string invoiceNumber = $"{shop.InvoicePrefix}{shop.NextInvoiceNumber:D6}";
            shop.NextInvoiceNumber++;

            // Create Sale entity with pre-initialized Guid Id so all ReferenceIds link in a single atomic commit
            var sale = new Sale
            {
                ShopId = shopId,
                CustomerId = customer?.Id,
                InvoiceNumber = invoiceNumber,
                InvoiceType = request.InvoiceType,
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
                Notes = request.Notes?.Trim()
            };

            // Verify stock availability & decrement inventory atomically (stock can never go negative)
            var stockMovements = new List<StockMovement>();
            foreach (var item in request.Items)
            {
                var product = products[item.ProductId];
                if (product.CurrentStock < item.Quantity)
                {
                    return Results.Conflict(new
                    {
                        Error = $"Insufficient stock for '{product.Name}'. Available: {product.CurrentStock:0.##}, Requested: {item.Quantity:0.##}. Stock cannot go negative."
                    });
                }
                product.DeductStock(item.Quantity, allowNegativeStock: false);

                stockMovements.Add(new StockMovement
                {
                    ShopId = shopId,
                    ProductId = product.Id,
                    MovementType = StockMovementType.Sale,
                    Quantity = -item.Quantity,
                    RemainingStockSnapshot = product.CurrentStock,
                    UnitCost = product.PurchasePrice,
                    ReferenceId = sale.Id,
                    Notes = $"Sale Invoice {invoiceNumber}"
                });
            }

            // Udhar Ledger Update if unpaid balance exists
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
                    Description = $"Credit Sale Invoice {invoiceNumber}"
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

            if (request.Payments != null)
            {
                foreach (var p in request.Payments)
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
            await context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            // Generate Thermal Receipt 58mm & 80mm + WhatsApp Share Bill
            var receipt58mm = ThermalReceiptFormatter.FormatReceipt(shop, sale, customer, ReceiptWidth.Width58mm);
            var receipt80mm = ThermalReceiptFormatter.FormatReceipt(shop, sale, customer, ReceiptWidth.Width80mm);
            var shareText = BuildWhatsAppBillText(shop, sale, customer);
            var whatsAppUrl = BuildWhatsAppUrl(customer?.PhoneNumber, shareText);

            return Results.Created($"/api/v1/sales/{sale.Id}", new
            {
                sale.Id,
                sale.InvoiceNumber,
                CustomerId = customer?.Id,
                CustomerName = customer?.Name ?? "Walk-in Customer",
                CustomerPhone = customer?.PhoneNumber,
                sale.TotalAmount,
                sale.PaidAmount,
                sale.BalanceAmount,
                sale.PaymentStatus,
                Receipt58mm = receipt58mm,
                Receipt80mm = receipt80mm,
                WhatsAppShareText = shareText,
                WhatsAppUrl = whatsAppUrl
            });
        });

        // 2. GET /api/v1/sales
        group.MapGet("/", async (
            [FromQuery] string? search,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] Guid? customerId,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 20 : Math.Min(pageSize.Value, 100);

            var query = context.Sales
                .AsNoTracking()
                .Include(s => s.Customer)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                query = query.Where(sale => sale.InvoiceNumber.Contains(s) || (sale.Customer != null && sale.Customer.Name.Contains(s)));
            }

            if (customerId.HasValue)
            {
                query = query.Where(sale => sale.CustomerId == customerId.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(sale => sale.CreatedAtUtc >= fromDate.Value.ToUniversalTime());
            }

            if (toDate.HasValue)
            {
                query = query.Where(sale => sale.CreatedAtUtc <= toDate.Value.ToUniversalTime());
            }

            var total = await query.CountAsync();
            var sales = await query
                .OrderByDescending(s => s.CreatedAtUtc)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(s => new
                {
                    s.Id,
                    s.InvoiceNumber,
                    s.CustomerId,
                    CustomerName = s.Customer != null ? s.Customer.Name : "Walk-in Customer",
                    CustomerPhone = s.Customer != null ? s.Customer.PhoneNumber : null,
                    s.TotalAmount,
                    s.PaidAmount,
                    s.BalanceAmount,
                    PaymentStatus = s.PaymentStatus.ToString(),
                    Status = s.Status.ToString(),
                    s.CreatedAtUtc
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = sales });
        });

        // 3. GET /api/v1/sales/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var sale = await context.Sales
                .AsNoTracking()
                .Include(s => s.Customer)
                .Include(s => s.Items)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
                return Results.NotFound(new { Error = "Sale not found." });

            var shop = await context.Shops.AsNoTracking().FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            var receipt58mm = shop != null ? ThermalReceiptFormatter.FormatReceipt(shop, sale, sale.Customer, ReceiptWidth.Width58mm) : null;
            var receipt80mm = shop != null ? ThermalReceiptFormatter.FormatReceipt(shop, sale, sale.Customer, ReceiptWidth.Width80mm) : null;
            var shareText = shop != null ? BuildWhatsAppBillText(shop, sale, sale.Customer) : null;
            var whatsAppUrl = shareText != null ? BuildWhatsAppUrl(sale.Customer?.PhoneNumber, shareText) : null;

            return Results.Ok(new
            {
                sale.Id,
                sale.InvoiceNumber,
                sale.CustomerId,
                CustomerName = sale.Customer?.Name ?? "Walk-in Customer",
                CustomerPhone = sale.Customer?.PhoneNumber,
                sale.SubTotal,
                sale.DiscountAmount,
                sale.TaxableAmount,
                sale.CgstAmount,
                sale.SgstAmount,
                sale.IgstAmount,
                sale.TotalAmount,
                sale.RoundOff,
                sale.PaidAmount,
                sale.BalanceAmount,
                PaymentStatus = sale.PaymentStatus.ToString(),
                Status = sale.Status.ToString(),
                sale.Notes,
                sale.CreatedAtUtc,
                Receipt58mm = receipt58mm,
                Receipt80mm = receipt80mm,
                WhatsAppShareText = shareText,
                WhatsAppUrl = whatsAppUrl,
                Items = sale.Items.Select(i => new
                {
                    i.Id,
                    i.ProductId,
                    i.ProductName,
                    i.HsnCode,
                    i.Quantity,
                    i.UnitPrice,
                    i.DiscountAmount,
                    i.TaxRatePercentage,
                    i.TaxAmount,
                    i.TotalAmount
                }),
                Payments = sale.Payments.Select(p => new
                {
                    PaymentMode = p.PaymentMode.ToString(),
                    p.Amount,
                    p.ReferenceTransactionNumber
                })
            });
        });

        // 3b. GET /api/v1/sales/{id}/share?phone=... (Send Bill to Particular Recipient via WhatsApp / SMS Text)
        group.MapGet("/{id:guid}/share", async (
            Guid id,
            [FromQuery] string? phone,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var sale = await context.Sales
                .AsNoTracking()
                .Include(s => s.Customer)
                .Include(s => s.Items)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
                return Results.NotFound(new { Error = "Sale not found." });

            var shop = await context.Shops.AsNoTracking().FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            if (shop == null)
                return Results.NotFound(new { Error = "Shop not found." });

            var recipientPhone = !string.IsNullOrWhiteSpace(phone) ? phone.Trim() : sale.Customer?.PhoneNumber;
            var shareText = BuildWhatsAppBillText(shop, sale, sale.Customer);
            var whatsAppUrl = BuildWhatsAppUrl(recipientPhone, shareText);

            return Results.Ok(new
            {
                sale.Id,
                sale.InvoiceNumber,
                RecipientName = sale.Customer?.Name ?? "Customer",
                RecipientPhone = recipientPhone,
                ShareText = shareText,
                WhatsAppUrl = whatsAppUrl
            });
        });

        // 4. POST /api/v1/sales/{id}/return (Cumulative-Safe Partial / Full Sales Return)
        group.MapPost("/{id:guid}/return", async (
            Guid id,
            [FromBody] SaleReturnRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (request.Items == null || request.Items.Count == 0)
                return Results.BadRequest(new { Error = "At least one return item is required." });

            await using var transaction = context.Database.IsRelational()
                ? await context.Database.BeginTransactionAsync()
                : null;

            var sale = await context.Sales
                .Include(s => s.Items)
                .Include(s => s.Customer)
                .Include(s => s.Returns)
                    .ThenInclude(r => r.Items)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
                return Results.NotFound(new { Error = "Sale not found." });

            if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.ReturnedFull)
                return Results.BadRequest(new { Error = "Sale is already cancelled or fully returned." });

            // Track total sold quantity and already-returned quantity per product
            var soldQtyByProduct = sale.Items
                .GroupBy(i => i.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            var alreadyReturnedQtyByProduct = sale.Returns
                .SelectMany(r => r.Items)
                .GroupBy(ri => ri.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            // Batch-load all restockable products in one query (eliminates N+1)
            var restockProductIds = request.Items.Where(i => i.IsRestocked).Select(i => i.ProductId).Distinct().ToList();
            var restockProducts = restockProductIds.Count > 0
                ? await context.Products.Where(p => restockProductIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id)
                : new Dictionary<Guid, Product>();

            decimal totalRefund = 0m;
            var returnItems = new List<SalesReturnItem>();
            var stockMovements = new List<StockMovement>();
            var requestedQtyTracker = new Dictionary<Guid, decimal>();

            foreach (var rItem in request.Items)
            {
                if (!soldQtyByProduct.TryGetValue(rItem.ProductId, out var totalSoldQty))
                    return Results.BadRequest(new { Error = $"Product '{rItem.ProductId}' was not in original invoice." });

                if (rItem.Quantity <= 0)
                    return Results.BadRequest(new { Error = $"Invalid return quantity '{rItem.Quantity}'." });

                var prevReturned = alreadyReturnedQtyByProduct.GetValueOrDefault(rItem.ProductId, 0m);
                var currentBatchRequested = requestedQtyTracker.GetValueOrDefault(rItem.ProductId, 0m);
                var remainingReturnable = totalSoldQty - prevReturned - currentBatchRequested;

                if (rItem.Quantity > remainingReturnable)
                {
                    return Results.BadRequest(new
                    {
                        Error = $"Return quantity '{rItem.Quantity}' exceeds remaining returnable quantity '{remainingReturnable}' for product '{rItem.ProductId}'."
                    });
                }

                requestedQtyTracker[rItem.ProductId] = currentBatchRequested + rItem.Quantity;

                var productSaleLines = sale.Items.Where(i => i.ProductId == rItem.ProductId).ToList();
                decimal totalLineAmount = productSaleLines.Sum(i => i.TotalAmount);
                decimal weightedUnitRefund = totalSoldQty > 0 ? totalLineAmount / totalSoldQty : 0m;
                decimal itemRefund = Math.Round(weightedUnitRefund * rItem.Quantity, 2, MidpointRounding.AwayFromZero);
                totalRefund += itemRefund;

                returnItems.Add(new SalesReturnItem
                {
                    ShopId = sale.ShopId,
                    ProductId = rItem.ProductId,
                    Quantity = rItem.Quantity,
                    UnitPrice = productSaleLines[0].UnitPrice,
                    RefundAmount = itemRefund,
                    IsRestocked = rItem.IsRestocked
                });

                if (rItem.IsRestocked && restockProducts.TryGetValue(rItem.ProductId, out var product))
                {
                    product.AddStock(rItem.Quantity);
                    stockMovements.Add(new StockMovement
                    {
                        ShopId = sale.ShopId,
                        ProductId = product.Id,
                        MovementType = StockMovementType.SaleReturn,
                        Quantity = rItem.Quantity,
                        RemainingStockSnapshot = product.CurrentStock,
                        UnitCost = product.PurchasePrice,
                        ReferenceId = sale.Id,
                        Notes = $"Return for Invoice {sale.InvoiceNumber}"
                    });
                }
            }

            var returnSeq = sale.Returns.Count + 1;
            var returnNumber = $"RET-{sale.InvoiceNumber}-{returnSeq:D2}";

            var salesReturn = new SalesReturn
            {
                ShopId = sale.ShopId,
                SaleId = sale.Id,
                ReturnNumber = returnNumber,
                RefundAmount = totalRefund,
                Reason = request.Reason?.Trim(),
                Items = returnItems
            };

            // Determine whether ALL sold units across all products have now been returned
            bool allItemsFullyReturned = soldQtyByProduct.All(kvp =>
            {
                var returnedTotal = alreadyReturnedQtyByProduct.GetValueOrDefault(kvp.Key, 0m) +
                                    requestedQtyTracker.GetValueOrDefault(kvp.Key, 0m);
                return returnedTotal >= kvp.Value;
            });

            sale.Status = allItemsFullyReturned ? SaleStatus.ReturnedFull : SaleStatus.ReturnedPartial;

            // If customer had an outstanding balance on this invoice, reduce it
            if (sale.BalanceAmount > 0 && sale.Customer != null)
            {
                decimal balanceReduction = Math.Min(sale.BalanceAmount, totalRefund);
                sale.Customer.CurrentBalance = Math.Max(0m, sale.Customer.CurrentBalance - balanceReduction);
                sale.BalanceAmount -= balanceReduction;

                if (sale.BalanceAmount == 0m)
                    sale.PaymentStatus = PaymentStatus.Paid;

                context.CustomerLedgerEntries.Add(new CustomerLedger
                {
                    ShopId = sale.ShopId,
                    CustomerId = sale.Customer.Id,
                    DebitAmount = 0m,
                    CreditAmount = balanceReduction,
                    BalanceAfterTransaction = sale.Customer.CurrentBalance,
                    ReferenceId = sale.Id,
                    Description = $"Credit reduction from Return {salesReturn.ReturnNumber}"
                });
            }

            context.SalesReturns.Add(salesReturn);
            context.StockMovements.AddRange(stockMovements);
            context.AuditLogs.Add(new AuditLog
            {
                ShopId = sale.ShopId,
                UserId = tenantService.UserId,
                Action = "SALES_RETURN_PROCESSED",
                EntityName = nameof(SalesReturn),
                EntityId = salesReturn.Id,
                NewValuesJson = JsonSerializer.Serialize(new { sale.InvoiceNumber, salesReturn.ReturnNumber, salesReturn.RefundAmount, Status = sale.Status.ToString() })
            });

            await context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            return Results.Ok(new
            {
                salesReturn.Id,
                salesReturn.ReturnNumber,
                salesReturn.RefundAmount,
                SaleStatus = sale.Status.ToString()
            });
        });

        // 5. POST /api/v1/sales/{id}/cancel (Invoice Cancellation — Owner / Manager only)
        group.MapPost("/{id:guid}/cancel", async (
            Guid id,
            [FromBody] CancelSaleRequest? request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            await using var transaction = context.Database.IsRelational()
                ? await context.Database.BeginTransactionAsync()
                : null;

            var sale = await context.Sales
                .Include(s => s.Items)
                .Include(s => s.Customer)
                .Include(s => s.Returns)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
                return Results.NotFound(new { Error = "Sale not found." });

            if (sale.Status == SaleStatus.Cancelled)
                return Results.BadRequest(new { Error = "Invoice is already cancelled." });

            if (sale.Returns.Any() || sale.Status == SaleStatus.ReturnedPartial || sale.Status == SaleStatus.ReturnedFull)
                return Results.BadRequest(new { Error = "Cannot cancel an invoice that already has processed returns. Process a remaining return instead." });

            var productIds = sale.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            var stockMovements = new List<StockMovement>();
            foreach (var item in sale.Items)
            {
                if (products.TryGetValue(item.ProductId, out var product))
                {
                    product.AddStock(item.Quantity);
                    stockMovements.Add(new StockMovement
                    {
                        ShopId = sale.ShopId,
                        ProductId = product.Id,
                        MovementType = StockMovementType.SaleReturn,
                        Quantity = item.Quantity,
                        RemainingStockSnapshot = product.CurrentStock,
                        UnitCost = item.PurchaseCostPerUnit,
                        ReferenceId = sale.Id,
                        Notes = $"Invoice Cancellation {sale.InvoiceNumber}"
                    });
                }
            }

            // Reverse outstanding customer Udhar balance on this invoice
            if (sale.BalanceAmount > 0 && sale.Customer != null)
            {
                var reversedBalance = sale.BalanceAmount;
                sale.Customer.CurrentBalance = Math.Max(0m, sale.Customer.CurrentBalance - reversedBalance);
                sale.BalanceAmount = 0m;

                context.CustomerLedgerEntries.Add(new CustomerLedger
                {
                    ShopId = sale.ShopId,
                    CustomerId = sale.Customer.Id,
                    DebitAmount = 0m,
                    CreditAmount = reversedBalance,
                    BalanceAfterTransaction = sale.Customer.CurrentBalance,
                    ReferenceId = sale.Id,
                    Description = $"Credit reversal from Cancelled Invoice {sale.InvoiceNumber}"
                });
            }

            var oldStatus = sale.Status;
            sale.Status = SaleStatus.Cancelled;
            if (!string.IsNullOrWhiteSpace(request?.Reason))
            {
                sale.Notes = string.IsNullOrWhiteSpace(sale.Notes)
                    ? $"Cancelled: {request.Reason.Trim()}"
                    : $"{sale.Notes} | Cancelled: {request.Reason.Trim()}";
            }

            context.StockMovements.AddRange(stockMovements);
            context.AuditLogs.Add(new AuditLog
            {
                ShopId = sale.ShopId,
                UserId = tenantService.UserId,
                Action = "INVOICE_CANCELLED",
                EntityName = nameof(Sale),
                EntityId = sale.Id,
                OldValuesJson = JsonSerializer.Serialize(new { Status = oldStatus.ToString(), sale.TotalAmount }),
                NewValuesJson = JsonSerializer.Serialize(new { Status = sale.Status.ToString(), Reason = request?.Reason?.Trim() })
            });

            await context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            return Results.Ok(new
            {
                sale.Id,
                sale.InvoiceNumber,
                Status = sale.Status.ToString(),
                RestockedItemsCount = stockMovements.Count
            });
        }).RequireAuthorization("RequireManagerOrAbove");

        return group;
    }

    private static string BuildWhatsAppBillText(Shop shop, Sale sale, Customer? customer)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"*{shop.Name}*");
        if (!string.IsNullOrWhiteSpace(shop.Gstin))
            sb.AppendLine($"GSTIN: {shop.Gstin}");
        if (!string.IsNullOrWhiteSpace(shop.Phone))
            sb.AppendLine($"Phone: {shop.Phone}");
        sb.AppendLine("----------------------------");
        sb.AppendLine($"*Invoice:* {sale.InvoiceNumber}");
        sb.AppendLine($"*Date:* {sale.CreatedAtUtc.ToLocalTime():dd/MM/yyyy hh:mm tt}");
        if (customer != null)
            sb.AppendLine($"*Customer:* {customer.Name} ({customer.PhoneNumber})");
        sb.AppendLine("----------------------------");
        foreach (var item in sale.Items)
        {
            sb.AppendLine($"• {item.ProductName} x {item.Quantity:0.##} = Rs. {item.TotalAmount:N2}");
        }
        sb.AppendLine("----------------------------");
        if (sale.DiscountAmount > 0)
            sb.AppendLine($"Discount: -Rs. {sale.DiscountAmount:N2}");
        var totalGst = sale.CgstAmount + sale.SgstAmount + sale.IgstAmount;
        if (totalGst > 0)
            sb.AppendLine($"GST: Rs. {totalGst:N2}");
        sb.AppendLine($"*Grand Total:* Rs. {sale.TotalAmount:N2}");
        sb.AppendLine($"*Paid:* Rs. {sale.PaidAmount:N2}");
        if (sale.BalanceAmount > 0)
            sb.AppendLine($"*Pending Udhar (This Bill):* Rs. {sale.BalanceAmount:N2}");
        if (customer != null && customer.CurrentBalance > 0)
            sb.AppendLine($"*Total Account Udhar Due:* Rs. {customer.CurrentBalance:N2}");
        if (!string.IsNullOrWhiteSpace(shop.UpiId))
        {
            var payeeName = string.IsNullOrWhiteSpace(shop.UpiPayeeName) ? shop.Name : shop.UpiPayeeName;
            var payableDue = sale.BalanceAmount > 0 ? sale.BalanceAmount : sale.TotalAmount;
            sb.AppendLine($"*Pay via UPI:* {shop.UpiId}");
            if (sale.BalanceAmount > 0)
            {
                var upiLink = $"upi://pay?pa={Uri.EscapeDataString(shop.UpiId)}&pn={Uri.EscapeDataString(payeeName)}&am={payableDue:0.00}&cu=INR&tn={Uri.EscapeDataString(sale.InvoiceNumber)}";
                sb.AppendLine($"UPI Link: {upiLink}");
            }
        }
        sb.AppendLine("----------------------------");
        sb.AppendLine(string.IsNullOrWhiteSpace(shop.TermsAndConditions)
            ? "Thank you for shopping with us!"
            : shop.TermsAndConditions);
        return sb.ToString().Trim();
    }

    private static string? BuildWhatsAppUrl(string? rawPhone, string shareText)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
            return null;

        var digits = new string(rawPhone.Where(char.IsDigit).ToArray());
        if (digits.Length == 10)
            digits = "91" + digits;

        if (digits.Length < 10)
            return null;

        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(shareText)}";
    }
}
