using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record CreateExpenseCategoryRequest(string Name, string? Description);
public record CreateExpenseRequest(
    Guid ExpenseCategoryId,
    DateTime? ExpenseDate,
    decimal Amount,
    PaymentMode PaymentMode,
    string Title,
    string? Description,
    string? ReceiptAttachmentUrl);

public static class ExpenseAndReportEndpoints
{
    public static RouteGroupBuilder MapExpenseAndReportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1").WithTags("Expenses & Reports").RequireAuthorization();

        // 1. GET /api/v1/expenses/categories
        group.MapGet("/expenses/categories", async (IApplicationDbContext context) =>
        {
            var categories = await context.ExpenseCategories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Description })
                .ToListAsync();

            return Results.Ok(categories);
        });

        // 2. POST /api/v1/expenses/categories
        group.MapPost("/expenses/categories", async (
            [FromBody] CreateExpenseCategoryRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Expense category name is required." });

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            var category = new ExpenseCategory
            {
                ShopId = shopId.Value,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                IsActive = true
            };

            context.ExpenseCategories.Add(category);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/expenses/categories/{category.Id}", new { category.Id, category.Name });
        });

        // 3. GET /api/v1/expenses
        group.MapGet("/expenses", async (
            [FromQuery] Guid? categoryId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 20 : Math.Min(pageSize, 100);

            var query = context.Expenses.Include(e => e.Category).AsQueryable();

            if (categoryId.HasValue)
            {
                query = query.Where(e => e.ExpenseCategoryId == categoryId.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(e => e.ExpenseDate >= fromDate.Value.ToUniversalTime());
            }

            if (toDate.HasValue)
            {
                query = query.Where(e => e.ExpenseDate <= toDate.Value.ToUniversalTime());
            }

            var total = await query.CountAsync();
            var expenses = await query
                .OrderByDescending(e => e.ExpenseDate)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(e => new
                {
                    e.Id,
                    CategoryName = e.Category != null ? e.Category.Name : "General",
                    e.Title,
                    e.Amount,
                    PaymentMode = e.PaymentMode.ToString(),
                    e.Description,
                    e.ExpenseDate,
                    e.ReceiptAttachmentUrl
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = expenses });
        });

        // 4. POST /api/v1/expenses
        group.MapPost("/expenses", async (
            [FromBody] CreateExpenseRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Title))
                return Results.BadRequest(new { Error = "Expense title is required." });

            if (request.Amount <= 0)
                return Results.BadRequest(new { Error = "Expense amount must be greater than zero." });

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            var category = await context.ExpenseCategories.FindAsync(request.ExpenseCategoryId);
            if (category == null)
                return Results.BadRequest(new { Error = "Invalid expense category." });

            var expense = new Expense
            {
                ShopId = shopId.Value,
                ExpenseCategoryId = category.Id,
                Title = request.Title.Trim(),
                Amount = request.Amount,
                PaymentMode = request.PaymentMode,
                Description = request.Description?.Trim(),
                ReceiptAttachmentUrl = request.ReceiptAttachmentUrl,
                ExpenseDate = request.ExpenseDate ?? DateTime.UtcNow
            };

            context.Expenses.Add(expense);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/expenses/{expense.Id}", new
            {
                expense.Id,
                expense.Title,
                expense.Amount,
                expense.ExpenseDate
            });
        });

        // 5. GET /api/v1/reports/profit-and-loss
        group.MapGet("/reports/profit-and-loss", async (
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            IApplicationDbContext context) =>
        {
            var salesQuery = context.Sales.Include(s => s.Items).AsQueryable();
            var expensesQuery = context.Expenses.AsQueryable();
            var returnsQuery = context.SalesReturns.AsQueryable();

            if (fromDate.HasValue)
            {
                var fromUtc = fromDate.Value.ToUniversalTime();
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc >= fromUtc);
                expensesQuery = expensesQuery.Where(e => e.ExpenseDate >= fromUtc);
                returnsQuery = returnsQuery.Where(r => r.CreatedAtUtc >= fromUtc);
            }

            if (toDate.HasValue)
            {
                var toUtc = toDate.Value.ToUniversalTime();
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc <= toUtc);
                expensesQuery = expensesQuery.Where(e => e.ExpenseDate <= toUtc);
                returnsQuery = returnsQuery.Where(r => r.CreatedAtUtc <= toUtc);
            }

            var sales = await salesQuery.ToListAsync();
            var returns = await returnsQuery.ToListAsync();
            var expenses = await expensesQuery.ToListAsync();

            decimal grossSales = sales.Sum(s => s.SubTotal);
            decimal totalDiscounts = sales.Sum(s => s.DiscountAmount);
            decimal totalReturns = returns.Sum(r => r.RefundAmount);
            decimal netRevenue = Math.Max(0m, grossSales - totalDiscounts - totalReturns);

            // Cost of Goods Sold: based on unit purchase costs recorded at sale item time
            decimal cogs = sales.SelectMany(s => s.Items).Sum(i => i.Quantity * i.PurchaseCostPerUnit);

            decimal grossProfit = netRevenue - cogs;
            decimal grossProfitMargin = netRevenue > 0 ? Math.Round((grossProfit / netRevenue) * 100m, 2) : 0m;

            decimal totalOperatingExpenses = expenses.Sum(e => e.Amount);
            decimal estimatedNetProfit = grossProfit - totalOperatingExpenses;
            decimal netProfitMargin = netRevenue > 0 ? Math.Round((estimatedNetProfit / netRevenue) * 100m, 2) : 0m;

            return Results.Ok(new
            {
                AccountingStandard = "Accrual-based Indian Retail Management Accounting",
                Period = new
                {
                    FromDate = fromDate ?? DateTime.MinValue,
                    ToDate = toDate ?? DateTime.UtcNow
                },
                TotalInvoices = sales.Count,
                GrossSales = grossSales,
                TotalDiscounts = totalDiscounts,
                TotalReturns = totalReturns,
                NetRevenue = netRevenue,
                CostOfGoodsSold = cogs,
                GrossProfit = grossProfit,
                GrossProfitMarginPercentage = grossProfitMargin,
                TotalOperatingExpenses = totalOperatingExpenses,
                EstimatedNetProfit = estimatedNetProfit,
                NetProfitMarginPercentage = netProfitMargin,
                ExpensesByCategory = expenses
                    .GroupBy(e => e.ExpenseCategoryId)
                    .Select(g => new { CategoryId = g.Key, TotalAmount = g.Sum(e => e.Amount) })
            });
        });

        // 6. GET /api/v1/reports/gst-summary (GSTR-1 & GSTR-3B Ready)
        group.MapGet("/reports/gst-summary", async (
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            IApplicationDbContext context) =>
        {
            var salesQuery = context.Sales.Include(s => s.Items).AsQueryable();

            if (fromDate.HasValue)
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc >= fromDate.Value.ToUniversalTime());

            if (toDate.HasValue)
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc <= toDate.Value.ToUniversalTime());

            var sales = await salesQuery.ToListAsync();

            decimal totalTaxable = sales.Sum(s => s.TaxableAmount);
            decimal totalCgst = sales.Sum(s => s.CgstAmount);
            decimal totalSgst = sales.Sum(s => s.SgstAmount);
            decimal totalIgst = sales.Sum(s => s.IgstAmount);
            decimal totalGst = totalCgst + totalSgst + totalIgst;

            var items = sales.SelectMany(s => s.Items).ToList();
            var slabBreakdown = items
                .GroupBy(i => i.TaxRatePercentage)
                .OrderBy(g => g.Key)
                .Select(g => new
                {
                    GstRatePercentage = g.Key,
                    TaxableTurnover = g.Sum(i => i.Quantity * i.UnitPrice - i.DiscountAmount),
                    TaxAmount = g.Sum(i => i.TaxAmount)
                });

            return Results.Ok(new
            {
                ReportType = "Indian GST Outward Supplies Summary (GSTR-1 Preparation)",
                TotalInvoices = sales.Count,
                TaxableTurnover = totalTaxable,
                TotalCgst = totalCgst,
                TotalSgst = totalSgst,
                TotalIgst = totalIgst,
                TotalGstCollected = totalGst,
                SlabBreakdown = slabBreakdown
            });
        });

        // 7. GET /api/v1/reports/inventory-valuation
        group.MapGet("/reports/inventory-valuation", async (IApplicationDbContext context) =>
        {
            var products = await context.Products.Where(p => p.IsActive).ToListAsync();

            var totalProducts = products.Count;
            var totalUnits = products.Sum(p => p.CurrentStock);
            var totalPurchaseValuation = products.Sum(p => p.CurrentStock * p.PurchasePrice);
            var totalRetailValuation = products.Sum(p => p.CurrentStock * p.SellingPrice);
            var potentialProfit = totalRetailValuation - totalPurchaseValuation;

            return Results.Ok(new
            {
                TotalActiveProducts = totalProducts,
                TotalUnitsInStock = totalUnits,
                TotalPurchaseCostValuation = totalPurchaseValuation,
                TotalPotentialRetailValuation = totalRetailValuation,
                PotentialGrossProfit = potentialProfit
            });
        });

        return group;
    }
}

