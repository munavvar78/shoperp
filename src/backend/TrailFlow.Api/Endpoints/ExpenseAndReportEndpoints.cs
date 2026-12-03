using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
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
        var group = routes.MapGroup("/api/v1")
            .WithTags("Expenses & Reports")
            .RequireAuthorization()
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. GET /api/v1/expenses/categories
        group.MapGet("/expenses/categories", async (IApplicationDbContext context) =>
        {
            var categories = await context.ExpenseCategories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Description })
                .ToListAsync();

            return Results.Ok(categories);
        }).RequireAuthorization("RequireManagerOrAbove");

        // 2. POST /api/v1/expenses/categories
        group.MapPost("/expenses/categories", async (
            [FromBody] CreateExpenseCategoryRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Expense category name is required." });

            var shopId = tenantService.ShopId!.Value;

            var category = new ExpenseCategory
            {
                ShopId = shopId,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                IsActive = true
            };

            context.ExpenseCategories.Add(category);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/expenses/categories/{category.Id}", new { category.Id, category.Name });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 3. GET /api/v1/expenses
        group.MapGet("/expenses", async (
            [FromQuery] Guid? categoryId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 20 : Math.Min(pageSize.Value, 100);

            var query = context.Expenses.AsNoTracking().Include(e => e.Category).AsQueryable();

            if (categoryId.HasValue)
                query = query.Where(e => e.ExpenseCategoryId == categoryId.Value);

            if (fromDate.HasValue)
                query = query.Where(e => e.ExpenseDate >= fromDate.Value.ToUniversalTime());

            if (toDate.HasValue)
                query = query.Where(e => e.ExpenseDate <= toDate.Value.ToUniversalTime());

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
        }).RequireAuthorization("RequireManagerOrAbove");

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

            var shopId = tenantService.ShopId!.Value;

            // Shop-scoped active category lookup (never FindAsync)
            var category = await context.ExpenseCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ExpenseCategoryId && c.IsActive);

            if (category == null)
                return Results.BadRequest(new { Error = "Invalid or inactive expense category." });

            var expense = new Expense
            {
                ShopId = shopId,
                ExpenseCategoryId = category.Id,
                Title = request.Title.Trim(),
                Amount = request.Amount,
                PaymentMode = request.PaymentMode,
                Description = request.Description?.Trim(),
                ReceiptAttachmentUrl = request.ReceiptAttachmentUrl?.Trim(),
                ExpenseDate = request.ExpenseDate?.ToUniversalTime() ?? DateTime.UtcNow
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
        }).RequireAuthorization("RequireManagerOrAbove");

        // 5. GET /api/v1/reports/profit-and-loss (SQL-aggregated, excludes cancelled sales)
        group.MapGet("/reports/profit-and-loss", async (
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            IApplicationDbContext context) =>
        {
            var fromUtc = fromDate?.ToUniversalTime();
            var toUtc = toDate?.ToUniversalTime();

            var salesQuery = context.Sales
                .AsNoTracking()
                .Where(s => s.Status != SaleStatus.Cancelled);

            var saleItemsQuery = context.SaleItems
                .AsNoTracking()
                .Where(i => i.Sale != null && i.Sale.Status != SaleStatus.Cancelled);

            var expensesQuery = context.Expenses.AsNoTracking().AsQueryable();
            var returnsQuery = context.SalesReturns.AsNoTracking().AsQueryable();

            if (fromUtc.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc >= fromUtc.Value);
                saleItemsQuery = saleItemsQuery.Where(i => i.Sale!.CreatedAtUtc >= fromUtc.Value);
                expensesQuery = expensesQuery.Where(e => e.ExpenseDate >= fromUtc.Value);
                returnsQuery = returnsQuery.Where(r => r.CreatedAtUtc >= fromUtc.Value);
            }

            if (toUtc.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc <= toUtc.Value);
                saleItemsQuery = saleItemsQuery.Where(i => i.Sale!.CreatedAtUtc <= toUtc.Value);
                expensesQuery = expensesQuery.Where(e => e.ExpenseDate <= toUtc.Value);
                returnsQuery = returnsQuery.Where(r => r.CreatedAtUtc <= toUtc.Value);
            }

            int totalInvoices = await salesQuery.CountAsync();
            decimal grossSales = await salesQuery.SumAsync(s => (decimal?)s.SubTotal) ?? 0m;
            decimal totalDiscounts = await salesQuery.SumAsync(s => (decimal?)s.DiscountAmount) ?? 0m;
            decimal totalReturns = await returnsQuery.SumAsync(r => (decimal?)r.RefundAmount) ?? 0m;
            decimal netRevenue = Math.Max(0m, grossSales - totalDiscounts - totalReturns);

            decimal cogs = await saleItemsQuery.SumAsync(i => (decimal?)(i.Quantity * i.PurchaseCostPerUnit)) ?? 0m;
            decimal grossProfit = netRevenue - cogs;
            decimal grossProfitMargin = netRevenue > 0 ? Math.Round((grossProfit / netRevenue) * 100m, 2) : 0m;

            decimal totalOperatingExpenses = await expensesQuery.SumAsync(e => (decimal?)e.Amount) ?? 0m;
            decimal estimatedNetProfit = grossProfit - totalOperatingExpenses;
            decimal netProfitMargin = netRevenue > 0 ? Math.Round((estimatedNetProfit / netRevenue) * 100m, 2) : 0m;

            var expensesByCategory = await expensesQuery
                .GroupBy(e => new { e.ExpenseCategoryId, CategoryName = e.Category != null ? e.Category.Name : "General" })
                .Select(g => new
                {
                    CategoryId = g.Key.ExpenseCategoryId,
                    CategoryName = g.Key.CategoryName,
                    TotalAmount = g.Sum(e => e.Amount)
                })
                .ToListAsync();

            return Results.Ok(new
            {
                AccountingStandard = "Accrual-based Indian Retail Management Accounting",
                Period = new
                {
                    FromDate = fromUtc ?? DateTime.MinValue,
                    ToDate = toUtc ?? DateTime.UtcNow
                },
                TotalInvoices = totalInvoices,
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
                ExpensesByCategory = expensesByCategory
            });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 6. GET /api/v1/reports/gst-summary (SQL-aggregated GSTR-1 / GSTR-3B Ready, excludes cancelled)
        group.MapGet("/reports/gst-summary", async (
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            IApplicationDbContext context) =>
        {
            var fromUtc = fromDate?.ToUniversalTime();
            var toUtc = toDate?.ToUniversalTime();

            var salesQuery = context.Sales
                .AsNoTracking()
                .Where(s => s.Status != SaleStatus.Cancelled);

            var saleItemsQuery = context.SaleItems
                .AsNoTracking()
                .Where(i => i.Sale != null && i.Sale.Status != SaleStatus.Cancelled);

            if (fromUtc.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc >= fromUtc.Value);
                saleItemsQuery = saleItemsQuery.Where(i => i.Sale!.CreatedAtUtc >= fromUtc.Value);
            }

            if (toUtc.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CreatedAtUtc <= toUtc.Value);
                saleItemsQuery = saleItemsQuery.Where(i => i.Sale!.CreatedAtUtc <= toUtc.Value);
            }

            int totalInvoices = await salesQuery.CountAsync();
            decimal totalTaxable = await salesQuery.SumAsync(s => (decimal?)s.TaxableAmount) ?? 0m;
            decimal totalCgst = await salesQuery.SumAsync(s => (decimal?)s.CgstAmount) ?? 0m;
            decimal totalSgst = await salesQuery.SumAsync(s => (decimal?)s.SgstAmount) ?? 0m;
            decimal totalIgst = await salesQuery.SumAsync(s => (decimal?)s.IgstAmount) ?? 0m;
            decimal totalGst = totalCgst + totalSgst + totalIgst;

            var slabBreakdown = await saleItemsQuery
                .GroupBy(i => i.TaxRatePercentage)
                .OrderBy(g => g.Key)
                .Select(g => new
                {
                    GstRatePercentage = g.Key,
                    TaxableTurnover = g.Sum(i => i.Quantity * i.UnitPrice - i.DiscountAmount),
                    TaxAmount = g.Sum(i => i.TaxAmount)
                })
                .ToListAsync();

            return Results.Ok(new
            {
                ReportType = "Indian GST Outward Supplies Summary (GSTR-1 Preparation)",
                TotalInvoices = totalInvoices,
                TaxableTurnover = totalTaxable,
                TotalCgst = totalCgst,
                TotalSgst = totalSgst,
                TotalIgst = totalIgst,
                TotalGstCollected = totalGst,
                SlabBreakdown = slabBreakdown
            });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 7. GET /api/v1/reports/inventory-valuation (SQL-aggregated)
        group.MapGet("/reports/inventory-valuation", async (IApplicationDbContext context) =>
        {
            var activeProducts = context.Products.AsNoTracking().Where(p => p.IsActive);

            var totalProducts = await activeProducts.CountAsync();
            var totalUnits = await activeProducts.SumAsync(p => (decimal?)p.CurrentStock) ?? 0m;
            var totalPurchaseValuation = await activeProducts.SumAsync(p => (decimal?)(p.CurrentStock * p.PurchasePrice)) ?? 0m;
            var totalRetailValuation = await activeProducts.SumAsync(p => (decimal?)(p.CurrentStock * p.SellingPrice)) ?? 0m;
            var potentialProfit = totalRetailValuation - totalPurchaseValuation;

            return Results.Ok(new
            {
                TotalActiveProducts = totalProducts,
                TotalUnitsInStock = totalUnits,
                TotalPurchaseCostValuation = totalPurchaseValuation,
                TotalPotentialRetailValuation = totalRetailValuation,
                PotentialGrossProfit = potentialProfit
            });
        }).RequireAuthorization("RequireInventoryAccess");

        // 8. GET /api/v1/reports/dashboard-summary (SQL-aggregated, excludes cancelled)
        group.MapGet("/reports/dashboard-summary", async (
            [FromQuery] string? period,
            IApplicationDbContext context) =>
        {
            var now = DateTime.UtcNow;
            DateTime fromUtc = period?.ToLowerInvariant() switch
            {
                "yesterday" => now.Date.AddDays(-1),
                "7days" => now.Date.AddDays(-7),
                "month" => new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                _ => now.Date
            };
            DateTime toUtc = period?.ToLowerInvariant() == "yesterday" ? now.Date : now;

            var salesQuery = context.Sales
                .AsNoTracking()
                .Where(s => s.Status != SaleStatus.Cancelled && s.CreatedAtUtc >= fromUtc && s.CreatedAtUtc <= toUtc);

            var saleItemsQuery = context.SaleItems
                .AsNoTracking()
                .Where(i => i.Sale != null && i.Sale.Status != SaleStatus.Cancelled && i.Sale.CreatedAtUtc >= fromUtc && i.Sale.CreatedAtUtc <= toUtc);

            var paymentsQuery = context.SalePayments
                .AsNoTracking()
                .Where(p => p.Sale != null && p.Sale.Status != SaleStatus.Cancelled && p.Sale.CreatedAtUtc >= fromUtc && p.Sale.CreatedAtUtc <= toUtc);

            decimal totalSales = await salesQuery.SumAsync(s => (decimal?)s.TotalAmount) ?? 0m;
            int billCount = await salesQuery.CountAsync();
            decimal netSubTotal = await salesQuery.SumAsync(s => (decimal?)(s.SubTotal - s.DiscountAmount)) ?? 0m;
            decimal cogs = await saleItemsQuery.SumAsync(i => (decimal?)(i.Quantity * i.PurchaseCostPerUnit)) ?? 0m;
            decimal grossProfit = Math.Max(0m, netSubTotal - cogs);

            decimal cashTotal = await paymentsQuery
                .Where(p => p.PaymentMode == PaymentMode.Cash)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            decimal upiTotal = await paymentsQuery
                .Where(p => p.PaymentMode == PaymentMode.Upi)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var lowStockCount = await context.Products
                .AsNoTracking()
                .CountAsync(p => p.IsActive && p.CurrentStock <= p.MinStockAlertLevel);

            var totalUdharDue = await context.Customers
                .AsNoTracking()
                .Where(c => c.IsActive && c.CurrentBalance > 0)
                .SumAsync(c => (decimal?)c.CurrentBalance) ?? 0m;

            return Results.Ok(new
            {
                TotalSales = totalSales,
                BillCount = billCount,
                GrossProfit = grossProfit,
                CashInHand = cashTotal,
                UpiOnline = upiTotal,
                TotalCreditDue = totalUdharDue,
                LowStockCount = lowStockCount
            });
        });

        return group;
    }
}
