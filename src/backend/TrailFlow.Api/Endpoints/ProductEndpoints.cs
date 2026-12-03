using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Application.Services;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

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
        var group = routes.MapGroup("/api/v1")
            .WithTags("Products & Inventory")
            .RequireAuthorization()
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. GET /api/v1/products
        group.MapGet("/products", async (
            [FromQuery] string? search,
            [FromQuery] Guid? categoryId,
            [FromQuery] bool? isLowStock,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 50 : Math.Min(pageSize.Value, 100);

            var query = context.Products
                .AsNoTracking()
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
                    CategoryId = prod.CategoryId,
                    CategoryName = prod.Category != null ? prod.Category.Name : null,
                    UnitId = prod.UnitId,
                    UnitSymbol = prod.Unit != null ? prod.Unit.Symbol : "pcs",
                    TaxRateId = prod.TaxRateId,
                    TaxRatePercentage = prod.TaxRate != null ? prod.TaxRate.RatePercentage : 0m,
                    prod.PurchasePrice,
                    prod.SellingPrice,
                    prod.Mrp,
                    prod.CurrentStock,
                    prod.MinStockAlertLevel,
                    prod.IsLowStock,
                    prod.ExpiryDate,
                    prod.BatchNumber,
                    ImageUrl = string.IsNullOrWhiteSpace(prod.ImageUrl)
                        ? ProductImageSuggestionService.GetDefaultImageUrl(prod.Name)
                        : prod.ImageUrl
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
                .AsNoTracking()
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

        // 3. POST /api/v1/products (Owner / Manager / InventoryManager)
        group.MapPost("/products", async (
            [FromBody] CreateProductRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Product name is required." });

            if (request.PurchasePrice < 0 || request.SellingPrice < 0 || request.Mrp < 0 ||
                request.InitialStock < 0 || request.MinStockAlertLevel < 0)
                return Results.BadRequest(new { Error = "Prices and stock quantities cannot be negative." });

            var shopId = tenantService.ShopId!.Value;
            var normalizedBarcode = request.Barcode?.Trim() ?? string.Empty;

            // Validate shop-scoped foreign keys to prevent cross-tenant FK injection
            if (request.CategoryId.HasValue && !await context.Categories.AnyAsync(c => c.Id == request.CategoryId.Value && c.IsActive))
                return Results.BadRequest(new { Error = "Specified category not found in your shop." });

            if (request.UnitId.HasValue && !await context.Units.AnyAsync(u => u.Id == request.UnitId.Value && u.IsActive))
                return Results.BadRequest(new { Error = "Specified unit not found in your shop." });

            if (request.TaxRateId.HasValue && !await context.TaxRates.AnyAsync(t => t.Id == request.TaxRateId.Value && t.IsActive))
                return Results.BadRequest(new { Error = "Specified tax rate not found in your shop." });

            // Check duplicate barcode within this shop
            if (!string.IsNullOrWhiteSpace(normalizedBarcode))
            {
                var barcodeExists = await context.Products
                    .AnyAsync(p => p.Barcode == normalizedBarcode && p.IsActive);

                if (barcodeExists)
                    return Results.BadRequest(new { Error = $"A product with barcode '{normalizedBarcode}' already exists in your shop." });
            }

            var product = new Product
            {
                ShopId = shopId,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                Sku = string.IsNullOrWhiteSpace(request.Sku) ? Guid.NewGuid().ToString("N")[..8].ToUpperInvariant() : request.Sku.Trim(),
                Barcode = normalizedBarcode,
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
                ImageUrl = string.IsNullOrWhiteSpace(request.ImageUrl)
                    ? ProductImageSuggestionService.GetDefaultImageUrl(request.Name)
                    : request.ImageUrl.Trim(),
                IsActive = true
            };

            context.Products.Add(product);

            // Record opening stock movement atomically in the same SaveChangesAsync
            if (request.InitialStock > 0)
            {
                context.StockMovements.Add(new StockMovement
                {
                    ShopId = shopId,
                    ProductId = product.Id,
                    MovementType = StockMovementType.AdjustmentUp,
                    Quantity = request.InitialStock,
                    RemainingStockSnapshot = request.InitialStock,
                    UnitCost = request.PurchasePrice,
                    Notes = "Opening stock initialization"
                });
            }

            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/products/{product.Id}", new
            {
                product.Id,
                product.Name,
                product.Barcode,
                product.SellingPrice,
                product.CurrentStock
            });
        }).RequireAuthorization("RequireInventoryAccess");

        // 4. PUT /api/v1/products/{id}
        group.MapPut("/products/{id:guid}", async (
            Guid id,
            [FromBody] UpdateProductRequest request,
            IApplicationDbContext context) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Product name is required." });

            if (request.PurchasePrice < 0 || request.SellingPrice < 0 || request.Mrp < 0 || request.MinStockAlertLevel < 0)
                return Results.BadRequest(new { Error = "Prices and minimum stock level cannot be negative." });

            var product = await context.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            if (request.CategoryId.HasValue && !await context.Categories.AnyAsync(c => c.Id == request.CategoryId.Value && c.IsActive))
                return Results.BadRequest(new { Error = "Specified category not found in your shop." });

            if (request.UnitId.HasValue && !await context.Units.AnyAsync(u => u.Id == request.UnitId.Value && u.IsActive))
                return Results.BadRequest(new { Error = "Specified unit not found in your shop." });

            if (request.TaxRateId.HasValue && !await context.TaxRates.AnyAsync(t => t.Id == request.TaxRateId.Value && t.IsActive))
                return Results.BadRequest(new { Error = "Specified tax rate not found in your shop." });

            var normalizedBarcode = request.Barcode?.Trim();
            if (!string.IsNullOrWhiteSpace(normalizedBarcode) && normalizedBarcode != product.Barcode)
            {
                var barcodeExists = await context.Products
                    .AnyAsync(p => p.Id != id && p.Barcode == normalizedBarcode && p.IsActive);

                if (barcodeExists)
                    return Results.BadRequest(new { Error = $"A product with barcode '{normalizedBarcode}' already exists." });

                product.Barcode = normalizedBarcode;
            }

            product.Name = request.Name.Trim();
            product.Description = request.Description?.Trim();
            product.Sku = request.Sku?.Trim() ?? product.Sku;
            product.HsnCode = request.HsnCode?.Trim();
            product.Brand = request.Brand?.Trim();
            if (request.CategoryId.HasValue)
                product.CategoryId = request.CategoryId;
            if (request.UnitId.HasValue)
                product.UnitId = request.UnitId;
            if (request.TaxRateId.HasValue)
                product.TaxRateId = request.TaxRateId;
            product.PurchasePrice = request.PurchasePrice;
            product.SellingPrice = request.SellingPrice;
            product.Mrp = request.Mrp;
            product.MinStockAlertLevel = request.MinStockAlertLevel;
            product.ExpiryDate = request.ExpiryDate;
            product.BatchNumber = request.BatchNumber?.Trim();
            if (request.ImageUrl != null)
                product.ImageUrl = request.ImageUrl;

            await context.SaveChangesAsync();
            return Results.Ok(new { product.Id, product.Name, product.SellingPrice, product.CurrentStock });
        }).RequireAuthorization("RequireInventoryAccess");

        // 5. DELETE /api/v1/products/{id}
        group.MapDelete("/products/{id:guid}", async (Guid id, IApplicationDbContext context) =>
        {
            var product = await context.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            product.IsActive = false;
            await context.SaveChangesAsync();

            return Results.Ok(new { Message = "Product archived successfully." });
        }).RequireAuthorization("RequireInventoryAccess");

        // 6. POST /api/v1/inventory/adjust (Double-Entry Stock Adjustment + legacy /products/adjust-stock alias)
        async Task<IResult> HandleAdjustStock(
            [FromBody] AdjustStockRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService)
        {
            if (request.Quantity <= 0)
                return Results.BadRequest(new { Error = "Adjustment quantity must be greater than zero." });

            var product = await context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive);
            if (product == null)
                return Results.NotFound(new { Error = "Product not found." });

            // Strict non-negative stock invariant: stock must always remain >= 0
            decimal signedDelta;
            switch (request.MovementType)
            {
                case StockMovementType.AdjustmentUp:
                    product.AddStock(request.Quantity);
                    signedDelta = request.Quantity;
                    break;

                case StockMovementType.AdjustmentDown:
                case StockMovementType.DamagedGoods:
                    if (product.CurrentStock < request.Quantity)
                    {
                        return Results.BadRequest(new
                        {
                            Error = $"Stock cannot be negative! '{product.Name}' only has {product.CurrentStock:0.##} in stock, cannot deduct {request.Quantity:0.##}."
                        });
                    }
                    product.DeductStock(request.Quantity, allowNegativeStock: false);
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
        }

        group.MapPost("/inventory/adjust", HandleAdjustStock)
            .RequireAuthorization("RequireInventoryAccess");

        // Backward-compatible alias for older mobile APKs
        group.MapPost("/products/adjust-stock", HandleAdjustStock)
            .RequireAuthorization("RequireInventoryAccess");

        // 7. GET /api/v1/inventory/movements
        group.MapGet("/inventory/movements", async (
            [FromQuery] Guid? productId,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            IApplicationDbContext context) =>
        {
            var p = !page.HasValue || page <= 0 ? 1 : page.Value;
            var size = !pageSize.HasValue || pageSize <= 0 ? 25 : Math.Min(pageSize.Value, 100);

            var query = context.StockMovements
                .AsNoTracking()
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

        // 8. Categories, Units & Tax Rates
        group.MapGet("/categories", async (IApplicationDbContext context) =>
        {
            var categories = await context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Description, c.ParentCategoryId })
                .ToListAsync();

            return Results.Ok(categories);
        });

        group.MapPost("/categories", async (
            [FromBody] CreateCategoryRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Category name is required." });

            if (request.ParentCategoryId.HasValue &&
                !await context.Categories.AnyAsync(c => c.Id == request.ParentCategoryId.Value && c.IsActive))
                return Results.BadRequest(new { Error = "Parent category not found in your shop." });

            var category = new Category
            {
                ShopId = tenantService.ShopId!.Value,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                ParentCategoryId = request.ParentCategoryId,
                IsActive = true
            };

            context.Categories.Add(category);
            await context.SaveChangesAsync();

            return Results.Created($"/api/v1/categories/{category.Id}", new { category.Id, category.Name });
        }).RequireAuthorization("RequireInventoryAccess");

        group.MapGet("/units", async (
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var shopId = tenantService.ShopId!.Value;
            var existingUnits = await context.Units
                .Where(u => u.IsActive)
                .ToListAsync();

            var standardUnits = new (string Name, string Symbol, BaseUnitType BaseType, decimal Factor)[]
            {
                ("Piece", "pcs", BaseUnitType.Piece, 1m),
                ("Kilogram", "kg", BaseUnitType.Kilogram, 1m),
                ("Gram", "g", BaseUnitType.Gram, 0.001m),
                ("Liter", "L", BaseUnitType.Litre, 1m),
                ("Milliliter", "ml", BaseUnitType.Millilitre, 0.001m),
                ("Packet", "pkt", BaseUnitType.Packet, 1m),
                ("Box", "box", BaseUnitType.Box, 1m)
            };

            var existingSymbols = new HashSet<string>(
                existingUnits.Select(u => u.Symbol.Trim()),
                StringComparer.OrdinalIgnoreCase);

            var addedAny = false;
            foreach (var std in standardUnits)
            {
                if (!existingSymbols.Contains(std.Symbol))
                {
                    var newUnit = new Unit
                    {
                        ShopId = shopId,
                        Name = std.Name,
                        Symbol = std.Symbol,
                        BaseType = std.BaseType,
                        ConversionFactor = std.Factor,
                        IsActive = true
                    };
                    context.Units.Add(newUnit);
                    existingUnits.Add(newUnit);
                    existingSymbols.Add(std.Symbol);
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                await context.SaveChangesAsync();
            }

            var displayOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["pcs"] = 0,
                ["kg"] = 1,
                ["g"] = 2,
                ["L"] = 3,
                ["ml"] = 4,
                ["pkt"] = 5,
                ["box"] = 6
            };

            var orderedUnits = existingUnits
                .OrderBy(u => displayOrder.TryGetValue(u.Symbol.Trim(), out var rank) ? rank : 100)
                .ThenBy(u => u.Name)
                .Select(u => new
                {
                    u.Id,
                    u.Name,
                    u.Symbol,
                    BaseType = u.BaseType.ToString(),
                    u.ConversionFactor
                })
                .ToList();

            return Results.Ok(orderedUnits);
        });

        group.MapGet("/tax-rates", async (IApplicationDbContext context) =>
        {
            var rates = await context.TaxRates
                .AsNoTracking()
                .Where(t => t.IsActive)
                .OrderBy(t => t.RatePercentage)
                .Select(t => new { t.Id, t.Name, t.RatePercentage, t.CgstRate, t.SgstRate, t.IgstRate })
                .ToListAsync();

            return Results.Ok(rates);
        });

        // 9. GET /api/v1/products/suggest-image (AI Smart Product Photo Suggestions — English/Hindi/Hinglish/Gujarati)
        group.MapGet("/products/suggest-image", ([FromQuery] string? name) =>
        {
            if (string.IsNullOrWhiteSpace(name))
                return Results.BadRequest(new { Error = "Product name is required for AI photo suggestions." });

            var response = ProductImageSuggestionService.SuggestImages(name);
            return Results.Ok(response);
        });

        // 10. POST /api/v1/products/upload-image (Secure User Image Upload with Magic-Byte Validation)
        group.MapPost("/products/upload-image", async (
            HttpRequest httpRequest,
            IWebHostEnvironment env,
            ICurrentTenantService tenantService) =>
        {
            if (!httpRequest.HasFormContentType)
                return Results.BadRequest(new { Error = "Multipart form data with an image file is required." });

            var form = await httpRequest.ReadFormAsync();
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { Error = "No image file provided." });

            const long maxBytes = 5 * 1024 * 1024; // 5 MB max
            if (file.Length > maxBytes)
                return Results.BadRequest(new { Error = "Image size cannot exceed 5 MB." });

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var allowedExts = new HashSet<string> { ".jpg", ".jpeg", ".png", ".webp" };
            if (!allowedExts.Contains(ext))
                return Results.BadRequest(new { Error = "Only JPG, PNG, and WEBP images are supported." });

            // Verify image magic bytes to prevent spoofed file uploads
            await using var stream = file.OpenReadStream();
            var header = new byte[12];
            var bytesRead = await stream.ReadAsync(header.AsMemory(0, 12));
            bool validMagic =
                (bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF) || // JPEG
                (bytesRead >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47) || // PNG
                (bytesRead >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                 header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50); // WEBP

            if (!validMagic)
                return Results.BadRequest(new { Error = "Uploaded file is not a valid JPG, PNG, or WEBP image." });

            var shopId = tenantService.ShopId!.Value;
            var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
            var targetDir = Path.Combine(webRoot, "uploads", "products", shopId.ToString("N"));
            Directory.CreateDirectory(targetDir);

            var fileName = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(targetDir, fileName);

            stream.Position = 0;
            await using (var outStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await stream.CopyToAsync(outStream);
            }

            var relativeUrl = $"/uploads/products/{shopId:N}/{fileName}";
            var absoluteUrl = $"{httpRequest.Scheme}://{httpRequest.Host}{relativeUrl}";

            return Results.Ok(new
            {
                ImageUrl = absoluteUrl,
                RelativePath = relativeUrl,
                FileName = fileName
            });
        }).RequireAuthorization("RequireInventoryAccess").DisableAntiforgery();

        return group;
    }
}
