using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;
using TrailFlow.Domain.Exceptions;

namespace TrailFlow.Api.Endpoints;

public record CreateProductRequest(
    string Name,
    string? Description,
    string? Sku,
    string Barcode,
    string? HsnCode,
    string? Brand,
    Guid? CategoryId,
    Guid? UnitId,
    Guid? TaxRateId,
    decimal PurchasePrice,
    decimal SellingPrice,
    decimal Mrp,
    decimal InitialStock,
    decimal MinStockAlertLevel,
    DateTime? ExpiryDate,
    string? BatchNumber,
    string? ImageUrl);

public record UpdateProductRequest(
    string Name,
    string? Description,
    string? Sku,
    string Barcode,
    string? HsnCode,
    string? Brand,
    Guid? CategoryId,
    Guid? UnitId,
    Guid? TaxRateId,
    decimal PurchasePrice,
    decimal SellingPrice,
    decimal Mrp,
    decimal MinStockAlertLevel,
    DateTime? ExpiryDate,
    string? BatchNumber,
    string? ImageUrl);

public record AdjustStockRequest(
    Guid ProductId,
    StockMovementType MovementType,
    decimal Quantity,
    string Notes);

public record CreateCategoryRequest(string Name, string? Description, Guid? ParentCategoryId);

public static class ProductEndpoints
{
    public static RouteGroupBuilder MapProductEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1").WithTags("Products & Inventory").RequireAuthorization();

        // 1. GET /api/v1/products
        group.MapGet("/products", async (
            [FromQuery] string? search,
            [FromQuery] Guid? categoryId,
            [FromQuery] bool? isLowStock,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 20 : Math.Min(pageSize, 100);

            var query = context.Products
                .Include(prod => prod.Category)
                .Include(prod => prod.Unit)
                .Include(prod => prod.TaxRate)
                .Where(prod => prod.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(prod =>
                    prod.Name.ToLower().Contains(s) ||
                    prod.Barcode.ToLower().Contains(s) ||
                    prod.Sku.ToLower().Contains(s));
            }

            if (categoryId.HasValue)
            {
                query = query.Where(prod => prod.CategoryId == categoryId.Value);
            }

            if (isLowStock == true)
            {
                query = query.Where(prod => prod.CurrentStock <= prod.MinStockAlertLevel);
            }

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(prod => prod.Name)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(prod => new
                {
                    prod.Id,
                    prod.Name,
                    prod.Description,
                    prod.Sku,
                    prod.Barcode,
                    prod.HsnCode,
                    prod.Brand,
                    CategoryName = prod.Category != null ? prod.Category.Name : null,
                    UnitSymbol = prod.Unit != null ? prod.Unit.Symbol : "pcs",
                    TaxRatePercentage = prod.TaxRate != null ? prod.TaxRate.RatePercentage : 0m,
                    prod.PurchasePrice,
                    prod.SellingPrice,
                    prod.Mrp,
                    prod.CurrentStock,
                    prod.MinStockAlertLevel,
                    prod.IsLowStock,
                    prod.ExpiryDate,
                    prod.BatchNumber,
                    prod.ImageUrl
                })
                .ToListAsync();

            return Results.Ok(new
            {
                TotalCount = totalCount,
                Page = p,
                PageSize = size,
                Items = items
            });
        });

        // 2. GET /api/v1/products/{id}
        group.MapGet("/products/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var product = await context.Products
                .Include(p => p.Category)
                .Include(p => p.Unit)
                .Include(p => p.TaxRate)
                .Include(p => p.StockMovements.OrderByDescending(sm => sm.CreatedAtUtc).Take(10))
                .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            return Results.Ok(new
            {
                product.Id,
                product.Name,
                product.Description,
                product.Sku,
                product.Barcode,
                product.HsnCode,
                product.Brand,
                CategoryId = product.CategoryId,
                CategoryName = product.Category?.Name,
                UnitId = product.UnitId,
                UnitSymbol = product.Unit?.Symbol ?? "pcs",
                TaxRateId = product.TaxRateId,
                TaxRatePercentage = product.TaxRate?.RatePercentage ?? 0m,
                product.PurchasePrice,
                product.SellingPrice,
                product.Mrp,
                product.CurrentStock,
                product.MinStockAlertLevel,
                product.IsLowStock,
                product.ExpiryDate,
                product.BatchNumber,
                product.ImageUrl,
                RecentMovements = product.StockMovements.Select(sm => new
                {
                    sm.Id,
                    MovementType = sm.MovementType.ToString(),
                    sm.Quantity,
                    sm.RemainingStockSnapshot,
                    sm.UnitCost,
                    sm.Notes,
                    sm.CreatedAtUtc
                })
            });
        });

        // 3. POST /api/v1/products
        group.MapPost("/products", async (
            [FromBody] CreateProductRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Product name is required." });

            var shopId = tenantService.ShopId;
            if (!shopId.HasValue)
                return Results.BadRequest(new { Error = "Active shop context is required." });

            // Check duplicate barcode within this shop
            if (!string.IsNullOrWhiteSpace(request.Barcode))
            {
                var barcodeExists = await context.Products
                    .AnyAsync(p => p.Barcode == request.Barcode.Trim() && p.IsActive);

                if (barcodeExists)
                    return Results.BadRequest(new { Error = $"A product with barcode '{request.Barcode}' already exists in your shop." });
            }

            var product = new Product
            {
                ShopId = shopId.Value,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                Sku = string.IsNullOrWhiteSpace(request.Sku) ? Guid.NewGuid().ToString("N")[..8].ToUpperInvariant() : request.Sku.Trim(),
                Barcode = request.Barcode.Trim(),
                HsnCode = request.HsnCode?.Trim(),
                Brand = request.Brand?.Trim(),
                CategoryId = request.CategoryId,
                UnitId = request.UnitId,
                TaxRateId = request.TaxRateId,
                PurchasePrice = request.PurchasePrice,
                SellingPrice = request.SellingPrice,
                Mrp = request.Mrp,
                CurrentStock = request.InitialStock,
                MinStockAlertLevel = request.MinStockAlertLevel,
                ExpiryDate = request.ExpiryDate,
                BatchNumber = request.BatchNumber?.Trim(),
                ImageUrl = request.ImageUrl,
                IsActive = true
            };

            context.Products.Add(product);
            await context.SaveChangesAsync();

            // Record initial opening stock movement in ledger if initial stock > 0
            if (request.InitialStock > 0)
            {
                var openingMovement = new StockMovement
                {
                    ShopId = shopId.Value,
                    ProductId = product.Id,
                    MovementType = StockMovementType.AdjustmentUp,
                    Quantity = request.InitialStock,
                    RemainingStockSnapshot = request.InitialStock,
                    UnitCost = request.PurchasePrice,
                    Notes = "Opening stock initialization"
                };
                context.StockMovements.Add(openingMovement);
                await context.SaveChangesAsync();
            }

            return Results.Created($"/api/v1/products/{product.Id}", new
            {
                product.Id,
                product.Name,
                product.Barcode,
                product.SellingPrice,
                product.CurrentStock
            });
        });

        // 4. PUT /api/v1/products/{id}
        group.MapPut("/products/{id:guid}", async (
            Guid id,
            [FromBody] UpdateProductRequest request,
            IApplicationDbContext context) =>
        {
            var product = await context.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            if (!string.IsNullOrWhiteSpace(request.Barcode) && request.Barcode.Trim() != product.Barcode)
            {
                var barcodeExists = await context.Products
                    .AnyAsync(p => p.Id != id && p.Barcode == request.Barcode.Trim() && p.IsActive);

                if (barcodeExists)
                    return Results.BadRequest(new { Error = $"A product with barcode '{request.Barcode}' already exists." });

                product.Barcode = request.Barcode.Trim();
            }

            product.Name = request.Name.Trim();
            product.Description = request.Description?.Trim();
            product.Sku = request.Sku?.Trim() ?? product.Sku;
            product.HsnCode = request.HsnCode?.Trim();
            product.Brand = request.Brand?.Trim();
            product.CategoryId = request.CategoryId;
            product.UnitId = request.UnitId;
            product.TaxRateId = request.TaxRateId;
            product.PurchasePrice = request.PurchasePrice;
            product.SellingPrice = request.SellingPrice;
            product.Mrp = request.Mrp;
            product.MinStockAlertLevel = request.MinStockAlertLevel;
            product.ExpiryDate = request.ExpiryDate;
            product.BatchNumber = request.BatchNumber?.Trim();
            product.ImageUrl = request.ImageUrl;

            await context.SaveChangesAsync();
            return Results.Ok(new { product.Id, product.Name, product.SellingPrice, product.CurrentStock });
        });

        // 5. DELETE /api/v1/products/{id}
        group.MapDelete("/products/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var product = await context.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            product.IsActive = false; // Soft archive
            await context.SaveChangesAsync();

            return Results.Ok(new { Message = "Product archived successfully." });
        });

        // 6. POST /api/v1/inventory/adjust (Double-Entry Stock Adjustment)
        group.MapPost("/inventory/adjust", async (
            [FromBody] AdjustStockRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (request.Quantity <= 0)
                return Results.BadRequest(new { Error = "Adjustment quantity must be greater than zero." });

            var product = await context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive);
            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            var shop = await context.Shops.FindAsync(tenantService.ShopId);
            bool allowNegative = shop?.AllowNegativeStock ?? false;

            decimal signedDelta = 0m;

            switch (request.MovementType)
            {
                case StockMovementType.AdjustmentUp:
                    product.AddStock(request.Quantity);
                    signedDelta = request.Quantity;
                    break;

                case StockMovementType.AdjustmentDown:
                case StockMovementType.DamagedGoods:
                    product.DeductStock(request.Quantity, allowNegative);
                    signedDelta = -request.Quantity;
                    break;

                default:
                    return Results.BadRequest(new { Error = "Invalid movement type for manual stock adjustment." });
            }

            var movement = new StockMovement
            {
                ShopId = product.ShopId,
                ProductId = product.Id,
                MovementType = request.MovementType,
                Quantity = signedDelta,
                RemainingStockSnapshot = product.CurrentStock,
                UnitCost = product.PurchasePrice,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? "Manual stock adjustment" : request.Notes.Trim()
            };

            context.StockMovements.Add(movement);
            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                product.Id,
                product.Name,
                AdjustedQuantity = signedDelta,
                NewStock = product.CurrentStock,
                MovementId = movement.Id
            });
        });

        // 7. GET /api/v1/inventory/movements
        group.MapGet("/inventory/movements", async (
            [FromQuery] Guid? productId,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            IApplicationDbContext context) =>
        {
            var p = page <= 0 ? 1 : page;
            var size = pageSize <= 0 ? 25 : Math.Min(pageSize, 100);

            var query = context.StockMovements
                .Include(sm => sm.Product)
                .AsQueryable();

            if (productId.HasValue)
            {
                query = query.Where(sm => sm.ProductId == productId.Value);
            }

            var total = await query.CountAsync();
            var movements = await query
                .OrderByDescending(sm => sm.CreatedAtUtc)
                .Skip((p - 1) * size)
                .Take(size)
                .Select(sm => new
                {
                    sm.Id,
                    sm.ProductId,
                    ProductName = sm.Product != null ? sm.Product.Name : string.Empty,
                    MovementType = sm.MovementType.ToString(),
                    sm.Quantity,
                    sm.RemainingStockSnapshot,
                    sm.UnitCost,
                    sm.Notes,
                    sm.CreatedAtUtc
                })
                .ToListAsync();

            return Results.Ok(new { TotalCount = total, Page = p, PageSize = size, Items = movements });
        });

        // 8. Categories
        group.MapGet("/categories", async (IApplicationDbContext context) =>
        {
            var categories = await context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Description })
                .ToListAsync();

            return Results.Ok(categories);
        });

        group.MapPost("/categories", async ([FromBody] CreateCategoryRequest request, IApplicationDbContext context, ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Category name is required." });

            var category = new Category
            {
                ShopId = tenantService.ShopId ?? Guid.Empty,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                ParentCategoryId = request.ParentCategoryId,
                IsActive = true
            };

            context.Categories.Add(category);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/categories/{category.Id}", new { category.Id, category.Name });
        });

        return group;
    }
}

