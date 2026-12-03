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
    string? Notes);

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

        // 7. POST /api/v1/customers/{id}/payments (Record repayment of Udhar with strict ledger reconciliation)
        group.MapPost("/{id:guid}/payments", async (
            Guid id,
            [FromBody] RecordCustomerPaymentRequest request,
            IApplicationDbContext context) =>
        {
            if (request.Amount <= 0)
                return Results.BadRequest(new { Error = "Payment amount must be greater than zero." });

            var customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
            if (customer == null)
                return Results.NotFound(new { Error = "Customer not found." });

            if (customer.CurrentBalance <= 0)
                return Results.BadRequest(new { Error = "Customer has no outstanding Udhar balance." });

            if (request.Amount > customer.CurrentBalance)
                return Results.BadRequest(new { Error = $"Payment amount Rs. {request.Amount:N2} exceeds outstanding Udhar balance of Rs. {customer.CurrentBalance:N2}." });

            var previousBalance = customer.CurrentBalance;
            customer.CurrentBalance -= request.Amount;

            var ledgerEntry = new CustomerLedger
            {
                ShopId = customer.ShopId,
                CustomerId = customer.Id,
                DebitAmount = 0m,
                CreditAmount = request.Amount,
                BalanceAfterTransaction = customer.CurrentBalance,
                Description = $"Udhar Repayment via {request.PaymentMode}. Ref: {request.ReferenceNumber ?? "N/A"}. {request.Notes}".Trim()
            };

            context.CustomerLedgerEntries.Add(ledgerEntry);
            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                customer.Id,
                customer.Name,
                PaymentReceived = request.Amount,
                PreviousBalance = previousBalance,
                RemainingBalance = customer.CurrentBalance,
                LedgerId = ledgerEntry.Id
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

            var message = $"Dear {customer.Name}, this is a gentle reminder from {shopName}. Your outstanding Udhar balance is Rs. {customer.CurrentBalance:N2}. Kindly settle the bill at your convenience. Thank you!";
            var digits = new string(customer.PhoneNumber.Where(char.IsDigit).ToArray());
            if (digits.Length == 10)
            {
                digits = "91" + digits;
            }
            var encodedMessage = Uri.EscapeDataString(message);
            var whatsappUrl = $"https://wa.me/{digits}?text={encodedMessage}";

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
}
