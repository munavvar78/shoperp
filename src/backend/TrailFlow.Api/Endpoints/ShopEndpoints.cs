using System.Text.Json;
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
    bool IsGstRegistered);

public static class ShopEndpoints
{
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
                shop.AllowNegativeStock
            });
        });

        // 2. PUT /api/v1/shop/profile (Dynamic Shop & Invoice Settings — Owner / Manager)
        group.MapPut("/profile", async (
            [FromBody] UpdateShopProfileRequest request,
            IApplicationDbContext context,
            ICurrentTenantService tenantService) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { Error = "Shop name is required." });

            if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid shop phone number is required." });

            var shop = await context.Shops.FirstOrDefaultAsync(s => s.Id == tenantService.ShopId!.Value);
            if (shop == null)
                return Results.NotFound(new { Error = "Shop not found." });

            var oldSnapshot = new
            {
                shop.Name,
                shop.Gstin,
                shop.InvoicePrefix,
                shop.IsGstRegistered,
                shop.TermsAndConditions
            };

            shop.Name = request.Name.Trim();
            shop.BusinessType = request.BusinessType;
            shop.Gstin = string.IsNullOrWhiteSpace(request.Gstin) ? null : request.Gstin.Trim().ToUpperInvariant();
            shop.AddressLine1 = request.AddressLine1?.Trim() ?? shop.AddressLine1;
            shop.AddressLine2 = request.AddressLine2?.Trim();
            shop.City = request.City?.Trim() ?? shop.City;
            shop.State = request.State?.Trim() ?? shop.State;
            shop.StateCode = string.IsNullOrWhiteSpace(request.StateCode) ? shop.StateCode : request.StateCode.Trim();
            shop.Pincode = request.Pincode?.Trim() ?? shop.Pincode;
            shop.Phone = request.Phone.Trim();
            shop.Email = request.Email?.Trim();
            shop.InvoicePrefix = string.IsNullOrWhiteSpace(request.InvoicePrefix) ? "INV-" : request.InvoicePrefix.Trim();
            shop.TermsAndConditions = string.IsNullOrWhiteSpace(request.TermsAndConditions) ? null : request.TermsAndConditions.Trim();
            shop.IsGstRegistered = request.IsGstRegistered;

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
                    shop.IsGstRegistered,
                    shop.TermsAndConditions
                })
            });

            await context.SaveChangesAsync();

            return Results.Ok(new
            {
                Message = "Shop and bill settings updated successfully.",
                shop.Id,
                shop.Name,
                shop.Gstin,
                shop.InvoicePrefix,
                shop.TermsAndConditions,
                shop.IsGstRegistered
            });
        }).RequireAuthorization("RequireManagerOrAbove");

        return group;
    }
}

