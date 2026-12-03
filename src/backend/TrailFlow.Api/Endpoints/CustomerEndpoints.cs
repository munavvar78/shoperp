using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record CreateCustomerRequest(
    string Name,
    string PhoneNumber,
    string? Email,
    string? Address,
    string? Gstin,
    string? StateCode,
    decimal CreditLimit);

public record UpdateCustomerRequest(
    string Name,
    string PhoneNumber,
    string? Email,
    string? Address,
    string? Gstin,
    string? StateCode,
    decimal CreditLimit);

public record RecordCustomerPaymentRequest(
    decimal Amount,
    PaymentMode PaymentMode,
    string? ReferenceNumber,
    string? Notes,
    Guid? SaleId = null);

public static class CustomerEndpoints
{
    public static RouteGroupBuilder MapCustomerEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/customers")
            .WithTags("Customers & Udhar")
            .RequireAuthorization("RequireBillingAccess")
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. GET /api/v1/customers
        group.MapGet("/", async (
            [FromQuery] string? search,
            [FromQuery] bool? hasOutstandingBalance,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 20 : Math.Min(pageSize.Value, 100);

            var query = context.Customers.AsNoTracking().Where(c => c.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(c => c.Name.ToLower().Contains(s) || c.PhoneNumber.Contains(s));
            }

            if (hasOutstandingBalance == true)
            {
                query = query.Where(c => c.CurrentBalance > 0);
            }

            var total = await query.CountAsync();
            var totalPendingUdhar = await context.Customers
                .AsNoTracking()
                .Where(c => c.IsActive && c.CurrentBalance > 0)
                .SumAsync(c => (decimal?)c.CurrentBalance) ?? 0m;
            var pendingCustomerCount = await context.Customers
                .AsNoTracking()
                .CountAsync(c => c.IsActive && c.CurrentBalance > 0);

            var customers = await query
                .OrderByDescending(c => c.CurrentBalance)
                .ThenBy(c => c.Name)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.PhoneNumber,
                    c.Email,
                    c.Address,
                    c.Gstin,
                    c.StateCode,
                    c.CreditLimit,
                    c.CurrentBalance,
                    HasOverdue = c.CurrentBalance > c.CreditLimit && c.CreditLimit > 0
                })
                .ToListAsync();

            return Results.Ok(new
            {
                TotalCount = total,
                Page = p,
                PageSize = size,
                TotalPendingUdhar = totalPendingUdhar,
                PendingCustomerCount = pendingCustomerCount,
                Items = customers
            });
        });

        // 2. GET /api/v1/customers/{id}
        group.MapGet("/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var customer = await context.Customers
                .AsNoTracking()
                .Include(c => c.LedgerEntries.OrderByDescending(l => l.CreatedAtUtc).Take(15))
                .FirstOrDefaultAsync(c => c.Id == id && c.IsActive);

            if (customer == null)
                return Results.NotFound(new { Error = "Customer not found." });

            return Results.Ok(new
            {
                customer.Id,
                customer.Name,
                customer.PhoneNumber,
                customer.Email,
                customer.Address,
                customer.Gstin,
                customer.StateCode,
                customer.CreditLimit,
                customer.CurrentBalance,
                RecentLedger = customer.LedgerEntries.Select(l => new
                {
                    l.Id,
                    l.DebitAmount,
                    l.CreditAmount,
                    l.BalanceAfterTransaction,
                    l.Description,
                    l.CreatedAtUtc
                })
            });
        });

        // 3. POST /api/v1/customers
        group.MapPost("/", async (
            [FromBody] CreateCustomerRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Customer name is required." });

            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid mobile phone number is required." });

            if (request.CreditLimit < 0)
                return Results.BadRequest(new { Error = "Credit limit cannot be negative." });

            var shopId = tenantService.ShopId!.Value;

            var customer = new Customer
            {
                ShopId = shopId,
                Name = request.Name.Trim(),
                PhoneNumber = request.PhoneNumber.Trim(),
                Email = request.Email?.Trim(),
                Address = request.Address?.Trim(),
                Gstin = request.Gstin?.Trim().ToUpperInvariant(),
                StateCode = request.StateCode?.Trim(),
                CreditLimit = request.CreditLimit,
                CurrentBalance = 0m,
                IsActive = true
            };

            context.Customers.Add(customer);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/customers/{customer.Id}", new
            {
                customer.Id,
                customer.Name,
                customer.PhoneNumber,
                customer.CreditLimit,
                customer.CurrentBalance
            });
        });

        // 4. PUT /api/v1/customers/{id}
        group.MapPut("/{id:guid}", async (
            Guid id,
            [FromBody] UpdateCustomerRequest request,
            IApplicationDbContext context) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Customer name is required." });

            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid mobile phone number is required." });

            if (request.CreditLimit < 0)
                return Results.BadRequest(new { Error = "Credit limit cannot be negative." });

            var customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
            if (customer == null)
                return Results.NotFound(new { Error = "Customer not found." });

            customer.Name = request.Name.Trim();
            customer.PhoneNumber = request.PhoneNumber.Trim();
            customer.Email = request.Email?.Trim();
            customer.Address = request.Address?.Trim();
            customer.Gstin = request.Gstin?.Trim().ToUpperInvariant();
            customer.StateCode = request.StateCode?.Trim();
            customer.CreditLimit = request.CreditLimit;

            await context.SaveChangesAsync();
            return Results.Ok(new { customer.Id, customer.Name, customer.CreditLimit, customer.CurrentBalance });
        });

        // 5. DELETE /api/v1/customers/{id} (Manager / Owner only)
        group.MapDelete("/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
            if (customer == null)
                return Results.NotFound(new { Error = "Customer not found." });

            if (customer.CurrentBalance > 0)
                return Results.BadRequest(new { Error = $"Cannot archive customer with active outstanding balance of Rs. {customer.CurrentBalance:N2}. Clear balance first." });

            customer.IsActive = false;
            await context.SaveChangesAsync();

            return Results.Ok(new { Message = "Customer archived successfully." });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 6. GET /api/v1/customers/{id}/ledger
        group.MapGet("/{id:guid}/ledger", async (
            Guid id,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var customerExists = await context.Customers.AsNoTracking().AnyAsync(c => c.Id == id);
            if (!customerExists)
                return Results.NotFound(new { Error = "Customer not found." });

            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 25 : Math.Min(pageSize.Value, 100);

            var query = context.CustomerLedgerEntries
                .AsNoTracking()
                .Where(l => l.CustomerId == id);

            var total = await query.CountAsync();
            var entries = await query
                .OrderByDescending(l => l.CreatedAtUtc)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(l => new
                {
                    l.Id,
                    l.DebitAmount,
                    l.CreditAmount,
                    l.BalanceAfterTransaction,
                    l.ReferenceId,
                    l.Description,
                    l.CreatedAtUtc
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = entries });
        });

        // 7. POST /api/v1/customers/{id}/payments (Atomic Udhar Settlement with Bill-Level FIFO Reconciliation + Receipt)
        group.MapPost("/{id:guid}/payments", async (
            Guid id,
            [FromBody] RecordCustomerPaymentRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (request.Amount <= 0)
                return Results.BadRequest(new { Error = "Payment amount must be greater than zero." });

            if (request.PaymentMode == PaymentMode.CreditUdhar)
                return Results.BadRequest(new { Error = "Cannot settle Udhar using Credit/Udhar mode. Select Cash, UPI, or Card." });

            await using var transaction = context.Database.IsRelational()
                ? await context.Database.BeginTransactionAsync()
                : null;

            var customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
            if (customer == null)
                return Results.NotFound(new { Error = "Customer not found." });

            if (customer.CurrentBalance <= 0)
                return Results.BadRequest(new { Error = "Customer has no outstanding Udhar balance." });

            if (request.Amount > customer.CurrentBalance)
                return Results.BadRequest(new { Error = $"Payment amount Rs. {request.Amount:N2} exceeds outstanding Udhar balance of Rs. {customer.CurrentBalance:N2}." });

            // Load unpaid/partial non-cancelled invoices for FIFO or targeted settlement
            var pendingSales = await context.Sales
                .Where(s => s.CustomerId == customer.Id
                    && s.Status != SaleStatus.Cancelled
                    && s.BalanceAmount > 0)
                .OrderBy(s => s.CreatedAtUtc)
                .ToListAsync();

            if (request.SaleId.HasValue)
            {
                var targetSale = pendingSales.FirstOrDefault(s => s.Id == request.SaleId.Value);
                if (targetSale == null)
                    return Results.BadRequest(new { Error = "Specified invoice does not belong to this customer or has no pending Udhar." });

                // Prioritize targeted invoice first, then carry any excess FIFO to remaining pending bills
                pendingSales.Remove(targetSale);
                pendingSales.Insert(0, targetSale);
            }

            var settledInvoices = new List<object>();
            var settledInvoiceNumbers = new List<string>();
            decimal remainingToAllocate = request.Amount;
            var trimmedRef = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? null : request.ReferenceNumber.Trim();

            foreach (var sale in pendingSales)
            {
                if (remainingToAllocate <= 0m) break;

                decimal applied = Math.Min(remainingToAllocate, sale.BalanceAmount);
                sale.PaidAmount += applied;
                sale.BalanceAmount -= applied;
                sale.PaymentStatus = sale.BalanceAmount <= 0m ? PaymentStatus.Paid : PaymentStatus.Partial;

                context.SalePayments.Add(new SalePayment
                {
                    ShopId = customer.ShopId,
                    SaleId = sale.Id,
                    PaymentMode = request.PaymentMode,
                    Amount = applied,
                    ReferenceTransactionNumber = trimmedRef ?? $"UDHAR-SETTLE-{DateTime.UtcNow:yyyyMMddHHmmss}"
                });

                settledInvoiceNumbers.Add(sale.InvoiceNumber);
                settledInvoices.Add(new
                {
                    sale.Id,
                    sale.InvoiceNumber,
                    AppliedAmount = applied,
                    RemainingBillBalance = sale.BalanceAmount,
                    PaymentStatus = sale.PaymentStatus.ToString()
                });

                remainingToAllocate -= applied;
            }

            var previousBalance = customer.CurrentBalance;
            customer.CurrentBalance = Math.Max(0m, customer.CurrentBalance - request.Amount);

            var billsSummary = settledInvoiceNumbers.Count > 0
                ? $" Bills: {string.Join(", ", settledInvoiceNumbers)}."
                : string.Empty;
            var notesSuffix = string.IsNullOrWhiteSpace(request.Notes) ? string.Empty : $" {request.Notes.Trim()}";

            var ledgerEntry = new CustomerLedger
            {
                ShopId = customer.ShopId,
                CustomerId = customer.Id,
                DebitAmount = 0m,
                CreditAmount = request.Amount,
                BalanceAfterTransaction = customer.CurrentBalance,
                ReferenceId = request.SaleId,
                Description = $"Udhar Settled via {request.PaymentMode}.{billsSummary} Ref: {trimmedRef ?? "N/A"}.{notesSuffix}".Trim()
            };

            context.CustomerLedgerEntries.Add(ledgerEntry);
            context.AuditLogs.Add(new AuditLog
            {
                ShopId = customer.ShopId,
                UserId = tenantService.UserId,
                Action = "UDHAR_SETTLED",
                EntityName = nameof(Customer),
                EntityId = customer.Id,
                OldValuesJson = JsonSerializer.Serialize(new { PreviousBalance = previousBalance }),
                NewValuesJson = JsonSerializer.Serialize(new
                {
                    PaymentReceived = request.Amount,
                    PaymentMode = request.PaymentMode.ToString(),
                    ReferenceNumber = trimmedRef,
                    RemainingBalance = customer.CurrentBalance,
                    SettledInvoices = settledInvoiceNumbers
                })
            });

            await context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            var shop = await context.Shops.AsNoTracking().FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            var receiptText = BuildSettlementReceiptText(shop, customer, request.Amount, request.PaymentMode, trimmedRef, settledInvoiceNumbers, previousBalance, customer.CurrentBalance);
            var whatsAppUrl = BuildWhatsAppUrl(customer.PhoneNumber, receiptText);

            return Results.Ok(new
            {
                customer.Id,
                customer.Name,
                PaymentReceived = request.Amount,
                PaymentMode = request.PaymentMode.ToString(),
                ReferenceNumber = trimmedRef,
                PreviousBalance = previousBalance,
                RemainingBalance = customer.CurrentBalance,
                LedgerId = ledgerEntry.Id,
                SettledInvoices = settledInvoices,
                ReceiptText = receiptText,
                WhatsAppUrl = whatsAppUrl
            });
        });

        // 8. GET /api/v1/customers/{id}/whatsapp-reminder
        group.MapGet("/{id:guid}/whatsapp-reminder", async (
            Guid id,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var customer = await context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.IsActive);

            if (customer == null)
                return Results.NotFound(new { Error = "Customer not found." });

            var shop = await context.Shops.AsNoTracking().FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            var shopName = shop?.Name ?? "our shop";

            var sb = new StringBuilder();
            sb.Append($"Dear {customer.Name}, this is a gentle reminder from *{shopName}*. Your outstanding Udhar balance is *Rs. {customer.CurrentBalance:N2}*.");
            if (!string.IsNullOrWhiteSpace(shop?.UpiId) && customer.CurrentBalance > 0)
            {
                var payeeName = string.IsNullOrWhiteSpace(shop.UpiPayeeName) ? shop.Name : shop.UpiPayeeName;
                var upiLink = $"upi://pay?pa={Uri.EscapeDataString(shop.UpiId)}&pn={Uri.EscapeDataString(payeeName)}&am={customer.CurrentBalance:0.00}&cu=INR&tn={Uri.EscapeDataString($"Udhar {customer.Name}")}";
                sb.Append($"\n\nPay easily via UPI ID: *{shop.UpiId}*\nDirect UPI Link: {upiLink}");
            }
            sb.Append("\nKindly settle at your convenience. Thank you!");

            var message = sb.ToString();
            var whatsappUrl = BuildWhatsAppUrl(customer.PhoneNumber, message);

            return Results.Ok(new
            {
                CustomerName = customer.Name,
                customer.PhoneNumber,
                customer.CurrentBalance,
                ReminderText = message,
                WhatsAppUrl = whatsappUrl
            });
        });

        return group;
    }

    private static string BuildSettlementReceiptText(
        Shop? shop,
        Customer customer,
        decimal amount,
        PaymentMode paymentMode,
        string? referenceNumber,
        List<string> settledInvoiceNumbers,
        decimal previousBalance,
        decimal remainingBalance)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"*{shop?.Name ?? "TrailFlow Store"}*");
        sb.AppendLine("*UDHAR PAYMENT RECEIPT*");
        sb.AppendLine("----------------------------");
        sb.AppendLine($"Customer: {customer.Name} ({customer.PhoneNumber})");
        sb.AppendLine($"Date: {DateTime.UtcNow.ToLocalTime():dd/MM/yyyy hh:mm tt}");
        sb.AppendLine($"Amount Received: *Rs. {amount:N2}*");
        sb.AppendLine($"Payment Mode: {paymentMode}");
        if (!string.IsNullOrWhiteSpace(referenceNumber))
            sb.AppendLine($"Ref / UTR: {referenceNumber}");
        if (settledInvoiceNumbers.Count > 0)
            sb.AppendLine($"Bills Settled: {string.Join(", ", settledInvoiceNumbers)}");
        sb.AppendLine("----------------------------");
        sb.AppendLine($"Previous Udhar: Rs. {previousBalance:N2}");
        sb.AppendLine(remainingBalance <= 0m
            ? "*Remaining Udhar: Rs. 0.00 (FULLY SETTLED)*"
            : $"*Remaining Udhar: Rs. {remainingBalance:N2}*");
        sb.AppendLine("----------------------------");
        sb.Append("Thank you for your payment!");
        return sb.ToString();
    }

    private static string BuildWhatsAppUrl(string phoneNumber, string message)
    {
        var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());
        if (digits.Length == 10)
        {
            digits = "91" + digits;
        }
        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(message)}";
    }
}
