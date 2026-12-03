using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record UpdateShopProfileRequest(
    string Name,
    BusinessType BusinessType,
    string? Gstin,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string State,
    string StateCode,
    string Pincode,
    string Phone,
    string? Email,
    string InvoicePrefix,
    string? TermsAndConditions,
    bool IsGstRegistered,
    string? UpiId = null,
    string? UpiPayeeName = null,
    string? UpiQrImageUrl = null,
    string? PreferredQrMode = null,
    long? NextInvoiceNumber = null);

public static class ShopEndpoints
{
    private static readonly Regex UpiVpaRegex = new(@"^[a-zA-Z0-9.\-_]{2,}@[a-zA-Z0-9.\-]{2,}$", RegexOptions.Compiled);
    private static readonly Regex GstinRegex = new(@"^[0-9A-Z]{15}$", RegexOptions.Compiled);

    public static RouteGroupBuilder MapShopEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/shop")
            .WithTags("Shop & Bill Settings")
            .RequireAuthorization()
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. GET /api/v1/shop/profile
        group.MapGet("/profile", async (
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var shop = await context.Shops
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);

            if (shop == null)
                return Results.NotFound(new { Error = "Shop not found." });

            return Results.Ok(new
            {
                shop.Id,
                shop.Name,
                BusinessType = shop.BusinessType,
                BusinessTypeName = shop.BusinessType.ToString(),
                shop.Gstin,
                shop.AddressLine1,
                shop.AddressLine2,
                shop.City,
                shop.State,
                shop.StateCode,
                shop.Pincode,
                shop.Phone,
                shop.Email,
                shop.InvoicePrefix,
                shop.NextInvoiceNumber,
                shop.TermsAndConditions,
                shop.IsGstRegistered,
                shop.AllowNegativeStock,
                shop.UpiId,
                shop.UpiPayeeName,
                shop.UpiQrImageUrl,
                PreferredQrMode = string.IsNullOrWhiteSpace(shop.PreferredQrMode) ? "Dynamic" : shop.PreferredQrMode
            });
        });

        // 2. PUT /api/v1/shop/profile (Dynamic Shop, Invoice & UPI QR Settings — Owner / Manager)
        group.MapPut("/profile", async (
            [FromBody] UpdateShopProfileRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Shop name is required." });

            if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid 10-digit shop phone number is required." });

            var normalizedGstin = string.IsNullOrWhiteSpace(request.Gstin)
                ? null
                : request.Gstin.Trim().ToUpperInvariant();
            if (normalizedGstin != null && !GstinRegex.IsMatch(normalizedGstin))
                return Results.BadRequest(new { Error = "GSTIN must be exactly 15 alphanumeric characters (e.g., 24AABCU9603R1ZM)." });

            var normalizedUpiId = string.IsNullOrWhiteSpace(request.UpiId)
                ? null
                : request.UpiId.Trim().ToLowerInvariant();
            if (normalizedUpiId != null && !UpiVpaRegex.IsMatch(normalizedUpiId))
                return Results.BadRequest(new { Error = "Invalid UPI ID format. Example: shopname@okaxis or 9876543210@ybl." });

            var qrMode = string.IsNullOrWhiteSpace(request.PreferredQrMode)
                ? null
                : request.PreferredQrMode.Trim();
            if (qrMode != null && qrMode != "Dynamic" && qrMode != "Uploaded")
                return Results.BadRequest(new { Error = "PreferredQrMode must be 'Dynamic' or 'Uploaded'." });

            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            if (shop == null)
                return Results.NotFound(new { Error = "Shop not found." });

            if (request.NextInvoiceNumber.HasValue)
            {
                if (request.NextInvoiceNumber.Value < shop.NextInvoiceNumber)
                {
                    return Results.BadRequest(new
                    {
                        Error = $"Next invoice number cannot be reduced below current sequence ({shop.NextInvoiceNumber})."
                    });
                }
                shop.NextInvoiceNumber = request.NextInvoiceNumber.Value;
            }

            var oldSnapshot = new
            {
                shop.Name,
                shop.Gstin,
                shop.InvoicePrefix,
                shop.NextInvoiceNumber,
                shop.IsGstRegistered,
                shop.TermsAndConditions,
                shop.UpiId,
                shop.UpiPayeeName,
                shop.UpiQrImageUrl,
                shop.PreferredQrMode
            };

            shop.Name = request.Name.Trim();
            shop.BusinessType = request.BusinessType;
            shop.Gstin = normalizedGstin;
            shop.AddressLine1 = request.AddressLine1?.Trim() ?? shop.AddressLine1;
            shop.AddressLine2 = string.IsNullOrWhiteSpace(request.AddressLine2) ? null : request.AddressLine2.Trim();
            shop.City = request.City?.Trim() ?? shop.City;
            shop.State = request.State?.Trim() ?? shop.State;
            shop.StateCode = string.IsNullOrWhiteSpace(request.StateCode) ? shop.StateCode : request.StateCode.Trim();
            shop.Pincode = request.Pincode?.Trim() ?? shop.Pincode;
            shop.Phone = request.Phone.Trim();
            shop.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            shop.InvoicePrefix = string.IsNullOrWhiteSpace(request.InvoicePrefix) ? "INV-" : request.InvoicePrefix.Trim();
            shop.TermsAndConditions = string.IsNullOrWhiteSpace(request.TermsAndConditions) ? null : request.TermsAndConditions.Trim();
            shop.IsGstRegistered = request.IsGstRegistered;

            shop.UpiId = normalizedUpiId;
            shop.UpiPayeeName = string.IsNullOrWhiteSpace(request.UpiPayeeName) ? null : request.UpiPayeeName.Trim();
            if (request.UpiQrImageUrl != null)
            {
                shop.UpiQrImageUrl = string.IsNullOrWhiteSpace(request.UpiQrImageUrl) ? null : request.UpiQrImageUrl.Trim();
            }
            if (qrMode != null)
            {
                shop.PreferredQrMode = qrMode;
            }

            context.AuditLogs.Add(new AuditLog
            {
                ShopId = shop.Id,
                UserId = tenantService.UserId,
                Action = "SHOP_PROFILE_UPDATED",
                EntityName = nameof(Shop),
                EntityId = shop.Id,
                OldValuesJson = JsonSerializer.Serialize(oldSnapshot),
                NewValuesJson = JsonSerializer.Serialize(new
                {
                    shop.Name,
                    shop.Gstin,
                    shop.InvoicePrefix,
                    shop.NextInvoiceNumber,
                    shop.IsGstRegistered,
                    shop.TermsAndConditions,
                    shop.UpiId,
                    shop.UpiPayeeName,
                    shop.UpiQrImageUrl,
                    shop.PreferredQrMode
                })
            });

            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                Message = "Shop, bill, and UPI settings updated successfully.",
                shop.Id,
                shop.Name,
                shop.Gstin,
                shop.InvoicePrefix,
                shop.NextInvoiceNumber,
                shop.TermsAndConditions,
                shop.IsGstRegistered,
                shop.UpiId,
                shop.UpiPayeeName,
                shop.UpiQrImageUrl,
                shop.PreferredQrMode
            });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 3. POST /api/v1/shop/upload-qr (Upload custom BharatPe / PhonePe / GPay / Paytm QR image)
        group.MapPost("/upload-qr", async (
            HttpRequest httpRequest,
            IWebHostEnvironment env,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (!httpRequest.HasFormContentType)
                return Results.BadRequest(new { Error = "Multipart form data with a QR image file is required." });

            var form = await httpRequest.ReadFormAsync();
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { Error = "No QR image file provided." });

            const long maxBytes = 5 * 1024 * 1024; // 5 MB max
            if (file.Length > maxBytes)
                return Results.BadRequest(new { Error = "QR image size cannot exceed 5 MB." });

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var allowedExts = new HashSet<string> { ".jpg", ".jpeg", ".png", ".webp" };
            if (!allowedExts.Contains(ext))
                return Results.BadRequest(new { Error = "Only JPG, PNG, and WEBP images are supported." });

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
            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == shopId);
            if (shop == null)
                return Results.NotFound(new { Error = "Shop not found." });

            var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
            var targetDir = Path.Combine(webRoot, "uploads", "shop-qr", shopId.ToString("N"));
            Directory.CreateDirectory(targetDir);

            var fileName = $"upi-qr-{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(targetDir, fileName);

            stream.Position = 0;
            await using (var outStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await stream.CopyToAsync(outStream);
            }

            var relativeUrl = $"/uploads/shop-qr/{shopId:N}/{fileName}";
            var absoluteUrl = $"{httpRequest.Scheme}://{httpRequest.Host}{relativeUrl}";

            shop.UpiQrImageUrl = absoluteUrl;
            if (string.IsNullOrWhiteSpace(shop.UpiId))
            {
                shop.PreferredQrMode = "Uploaded";
            }

            context.AuditLogs.Add(new AuditLog
            {
                ShopId = shop.Id,
                UserId = tenantService.UserId,
                Action = "SHOP_UPI_QR_UPLOADED",
                EntityName = nameof(Shop),
                EntityId = shop.Id,
                NewValuesJson = JsonSerializer.Serialize(new { shop.UpiQrImageUrl, shop.PreferredQrMode })
            });

            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                ImageUrl = absoluteUrl,
                RelativePath = relativeUrl,
                FileName = fileName,
                shop.PreferredQrMode
            });
        }).RequireAuthorization("RequireManagerOrAbove").DisableAntiforgery();

        // 4. DELETE /api/v1/shop/upload-qr (Remove custom uploaded QR image)
        group.MapDelete("/upload-qr", async (
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            if (shop == null)
                return Results.NotFound(new { Error = "Shop not found." });

            shop.UpiQrImageUrl = null;
            shop.PreferredQrMode = "Dynamic";

            context.AuditLogs.Add(new AuditLog
            {
                ShopId = shop.Id,
                UserId = tenantService.UserId,
                Action = "SHOP_UPI_QR_REMOVED",
                EntityName = nameof(Shop),
                EntityId = shop.Id
            });

            await context.SaveChangesAsync();

            return Results.Ok(new { Message = "Uploaded UPI QR image removed.", shop.PreferredQrMode });
        }).RequireAuthorization("RequireManagerOrAbove");

        return group;
    }
}
