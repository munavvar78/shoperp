using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Application.Services;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Domain.Exceptions;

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

public static class BillingEndpoints
{
    public static RouteGroupBuilder MapBillingEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/sales").WithTags("Billing & POS").RequireAuthorization();

        // 1. POST /api/v1/sales/checkout (Sub-second atomic invoice creation)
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

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            // IDEMPOTENCY CHECK: Return existing invoice if already processed
            var existingSale = await context.Sales
                .Include(s => s.Items)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.IdempotencyKey == request.IdempotencyKey.Trim());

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

            var shop = await context.Shops.FindAsync(shopId.Value);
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

            // Prepare GST calculation input
            var gstInputs = new List<GstItemInput>();
            foreach (var item in request.Items)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                    return Results.BadRequest(new { Error = $"Product '{item.ProductId}' not found or inactive." });

                if (item.Quantity <= 0)
                    return Results.BadRequest(new { Error = $"Invalid quantity '{item.Quantity}' for product '{product.Name}'." });

                decimal unitPrice = item.UnitPrice ?? product.SellingPrice;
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

            // Verify stock availability & decrement inventory atomically
            var stockMovements = new List<StockMovement>();
            foreach (var item in request.Items)
            {
                var product = products[item.ProductId];
                product.DeductStock(item.Quantity, shop.AllowNegativeStock);

                stockMovements.Add(new StockMovement
                {
                    ShopId = shopId.Value,
                    ProductId = product.Id,
                    MovementType = StockMovementType.Sale,
                    Quantity = -item.Quantity,
                    RemainingStockSnapshot = product.CurrentStock,
                    UnitCost = product.PurchasePrice,
                    Notes = $"Sale Checkout"
                });
            }

            // Generate Sequential Invoice Number
            string invoiceNumber = $"{shop.InvoicePrefix}{shop.NextInvoiceNumber:D6}";
            shop.NextInvoiceNumber++;

            // Compute Payments & Udhar
            decimal totalPaid = request.Payments?.Sum(p => p.Amount) ?? 0m;
            decimal balance = Math.Max(0m, gstResult.FinalPayableAmount - totalPaid);

            var paymentStatus = balance == 0m
                ? PaymentStatus.Paid
                : totalPaid > 0m
                    ? PaymentStatus.Partial
                    : PaymentStatus.Unpaid;

            // Udhar Ledger Update if unpaid balance exists
            if (balance > 0)
            {
                if (customer == null)
                    return Results.BadRequest(new { Error = "Credit (Udhar) sale requires selecting or creating a customer." });

                customer.CurrentBalance += balance;
                var customerLedger = new CustomerLedger
                {
                    ShopId = shopId.Value,
                    CustomerId = customer.Id,
                    DebitAmount = balance,
                    CreditAmount = 0m,
                    BalanceAfterTransaction = customer.CurrentBalance,
                    Description = $"Credit Sale Invoice {invoiceNumber}"
                };
                context.CustomerLedgerEntries.Add(customerLedger);
            }

            // Create Sale entity
            var sale = new Sale
            {
                ShopId = shopId.Value,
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
                IdempotencyKey = request.IdempotencyKey.Trim(),
                Notes = request.Notes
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

            if (request.Payments != null)
            {
                foreach (var p in request.Payments)
                {
                    sale.Payments.Add(new SalePayment
                    {
                        ShopId = shopId.Value,
                        PaymentMode = p.PaymentMode,
                        Amount = p.Amount,
                        ReferenceTransactionNumber = p.ReferenceTransactionNumber
                    });
                }
            }

            context.Sales.Add(sale);
            context.StockMovements.AddRange(stockMovements);
            await context.SaveChangesAsync();

            // Link reference id to stock movements
            foreach (var sm in stockMovements)
            {
                sm.ReferenceId = sale.Id;
            }
            await context.SaveChangesAsync();

            // Generate Thermal Receipt 58mm & 80mm
            var receipt58mm = ThermalReceiptFormatter.FormatReceipt(shop, sale, customer, ReceiptWidth.Width58mm);
            var receipt80mm = ThermalReceiptFormatter.FormatReceipt(shop, sale, customer, ReceiptWidth.Width80mm);

            return Results.Created($"/api/v1/sales/{sale.Id}", new
            {
                sale.Id,
                sale.InvoiceNumber,
                sale.TotalAmount,
                sale.PaidAmount,
                sale.BalanceAmount,
                sale.PaymentStatus,
                Receipt58mm = receipt58mm,
                Receipt80mm = receipt80mm
            });
        });

        // 2. GET /api/v1/sales
        group.MapGet("/", async (
            [FromQuery] string? search,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] Guid? customerId,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 20 : Math.Min(pageSize, 100);

            var query = context.Sales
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
                    CustomerName = s.Customer != null ? s.Customer.Name : "Walk-in Customer",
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
            IApplicationDbContext context) =>
        {
            var sale = await context.Sales
                .Include(s => s.Customer)
                .Include(s => s.Items)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
                return Results.NotFound(new { Error = "Sale not found." });

            return Results.Ok(new
            {
                sale.Id,
                sale.InvoiceNumber,
                CustomerName = sale.Customer?.Name,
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
                sale.CreatedAtUtc,
                Items = sale.Items.Select(i => new
                {
                    i.Id,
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

        // 4. POST /api/v1/sales/{id}/return (Partial / Full Sales Return)
        group.MapPost("/{id:guid}/return", async (
            Guid id,
            [FromBody] SaleReturnRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var sale = await context.Sales
                .Include(s => s.Items)
                .Include(s => s.Customer)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
                return Results.NotFound(new { Error = "Sale not found." });

            if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.ReturnedFull)
                return Results.BadRequest(new { Error = "Sale is already cancelled or fully returned." });

            decimal totalRefund = 0m;
            var returnItems = new List<SalesReturnItem>();
            var stockMovements = new List<StockMovement>();

            foreach (var rItem in request.Items)
            {
                var saleItem = sale.Items.FirstOrDefault(i => i.ProductId == rItem.ProductId);
                if (saleItem == null)
                    return Results.BadRequest(new { Error = $"Product '{rItem.ProductId}' was not in original invoice." });

                if (rItem.Quantity <= 0 || rItem.Quantity > saleItem.Quantity)
                    return Results.BadRequest(new { Error = $"Invalid return quantity '{rItem.Quantity}'." });

                decimal itemRefund = (saleItem.TotalAmount / saleItem.Quantity) * rItem.Quantity;
                totalRefund += itemRefund;

                returnItems.Add(new SalesReturnItem
                {
                    ShopId = sale.ShopId,
                    ProductId = rItem.ProductId,
                    Quantity = rItem.Quantity,
                    UnitPrice = saleItem.UnitPrice,
                    RefundAmount = itemRefund,
                    IsRestocked = rItem.IsRestocked
                });

                if (rItem.IsRestocked)
                {
                    var product = await context.Products.FindAsync(rItem.ProductId);
                    if (product != null)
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
            }

            var salesReturn = new SalesReturn
            {
                ShopId = sale.ShopId,
                SaleId = sale.Id,
                ReturnNumber = $"RET-{sale.InvoiceNumber}",
                RefundAmount = totalRefund,
                Reason = request.Reason,
                Items = returnItems
            };

            sale.Status = totalRefund >= sale.TotalAmount ? SaleStatus.ReturnedFull : SaleStatus.ReturnedPartial;

            // If customer had an outstanding balance on this invoice, reduce it
            if (sale.BalanceAmount > 0 && sale.Customer != null)
            {
                decimal balanceReduction = Math.Min(sale.BalanceAmount, totalRefund);
                sale.Customer.CurrentBalance -= balanceReduction;
                sale.BalanceAmount -= balanceReduction;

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
            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                salesReturn.Id,
                salesReturn.ReturnNumber,
                salesReturn.RefundAmount,
                SaleStatus = sale.Status.ToString()
            });
        });

        return group;
    }
}

