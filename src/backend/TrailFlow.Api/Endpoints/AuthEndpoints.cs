using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record SendOtpRequest(string PhoneNumber);
public record VerifyOtpRequest(string PhoneNumber, string OtpCode, string DeviceId, string? DeviceName);
public record QuickPinLoginRequest(string PhoneNumber, string Pin, string DeviceId);
public record RefreshTokenRequest(string RefreshToken, string DeviceId);
public record RegisterShopRequest(
    string ShopName,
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
    bool IsGstRegistered,
    bool AllowNegativeStock);
public record SwitchShopRequest(Guid ShopId, string DeviceId);

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/auth").WithTags("Authentication");

        group.MapPost("/otp/send", async (
            [FromBody] SendOtpRequest request,
            IApplicationDbContext context,
            ISmsProvider smsProvider,
            IPasswordHasher passwordHasher) =>
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Length < 10)
                return Results.BadRequest(new { Error = "Valid 10-digit mobile number is required." });

            var normalizedPhone = request.PhoneNumber.Trim();

            // Generate secure 6-digit OTP
            var otpNumber = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
            var otpHash = passwordHasher.HashPassword(otpNumber);

            var otpEntity = new OtpVerification
            {
                PhoneNumber = normalizedPhone,
                OtpCodeHash = otpHash,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                AttemptCount = 0,
                IsVerified = false
            };

            context.OtpVerifications.Add(otpEntity);
            await context.SaveChangesAsync();

            await smsProvider.SendOtpAsync(normalizedPhone, otpNumber);

            return Results.Ok(new
            {
                Message = "OTP sent successfully.",
                ExpiresInSeconds = 300
            });
        });

        group.MapPost("/otp/verify", async (
            [FromBody] VerifyOtpRequest request,
            IApplicationDbContext context,
            IPasswordHasher passwordHasher,
            ITokenService tokenService) =>
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.OtpCode))
                return Results.BadRequest(new { Error = "Mobile number and OTP code are required." });

            var normalizedPhone = request.PhoneNumber.Trim();

            var otpRecord = await context.OtpVerifications
                .Where(o => o.PhoneNumber == normalizedPhone && !o.IsVerified)
                .OrderByDescending(o => o.CreatedAtUtc)
                .FirstOrDefaultAsync();

            if (otpRecord == null || otpRecord.IsExpired)
                return Results.BadRequest(new { Error = "Invalid or expired OTP." });

            if (otpRecord.AttemptCount >= 5)
                return Results.BadRequest(new { Error = "Too many failed attempts. Please request a new OTP." });

            otpRecord.AttemptCount++;

            if (!passwordHasher.VerifyPassword(request.OtpCode.Trim(), otpRecord.OtpCodeHash))
            {
                await context.SaveChangesAsync();
                return Results.BadRequest(new { Error = "Invalid OTP code." });
            }

            otpRecord.IsVerified = true;

            // Find or create User
            var user = await context.Users.FirstOrDefaultAsync(u => u.PhoneNumber == normalizedPhone);
            bool isNewUser = false;

            if (user == null)
            {
                isNewUser = true;
                user = new User
                {
                    PhoneNumber = normalizedPhone,
                    FullName = "Shopkeeper",
                    IsActive = true
                };
                context.Users.Add(user);
                await context.SaveChangesAsync();
            }

            // Check if user already has an active shop
            var userShop = await context.ShopUsers
                .Include(su => su.Shop)
                .FirstOrDefaultAsync(su => su.UserId == user.Id && su.IsActive);

            var tokenResponse = await tokenService.GenerateTokensAsync(
                user,
                userShop?.ShopId,
                userShop?.Role.ToString(),
                request.DeviceId,
                request.DeviceName);

            return Results.Ok(new
            {
                tokenResponse.AccessToken,
                tokenResponse.RefreshToken,
                tokenResponse.ExpiresAtUtc,
                tokenResponse.UserId,
                tokenResponse.ActiveShopId,
                ShopName = userShop?.Shop?.Name,
                tokenResponse.Role,
                IsNewUser = isNewUser,
                HasShop = userShop != null
            });
        });

        group.MapPost("/quick-pin-login", async (
            [FromBody] QuickPinLoginRequest request,
            IApplicationDbContext context,
            IPasswordHasher passwordHasher,
            ITokenService tokenService) =>
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.PhoneNumber == request.PhoneNumber.Trim() && u.IsActive);
            if (user == null || string.IsNullOrEmpty(user.QuickPinHash))
                return Results.BadRequest(new { Error = "Quick PIN not configured or invalid credentials." });

            if (!passwordHasher.VerifyPassword(request.Pin, user.QuickPinHash))
                return Results.BadRequest(new { Error = "Invalid Quick PIN." });

            var userShop = await context.ShopUsers
                .FirstOrDefaultAsync(su => su.UserId == user.Id && su.IsActive);

            var tokens = await tokenService.GenerateTokensAsync(
                user,
                userShop?.ShopId,
                userShop?.Role.ToString(),
                request.DeviceId);

            return Results.Ok(tokens);
        });

        group.MapPost("/refresh", async (
            [FromBody] RefreshTokenRequest request,
            ITokenService tokenService) =>
        {
            var result = await tokenService.RotateRefreshTokenAsync(request.RefreshToken, request.DeviceId);
            if (result.IsFailure)
                return Results.Unauthorized();

            return Results.Ok(result.Value);
        });

        group.MapPost("/shop/register", async (
            [FromBody] RegisterShopRequest request,
            ClaimsPrincipal principal,
            IApplicationDbContext context,
            ITokenService tokenService) =>
        {
            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var user = await context.Users.FindAsync(userId);
            if (user == null)
                return Results.Unauthorized();

            var shop = new Shop
            {
                Name = request.ShopName.Trim(),
                BusinessType = request.BusinessType,
                Gstin = request.Gstin?.Trim().ToUpperInvariant(),
                AddressLine1 = request.AddressLine1.Trim(),
                AddressLine2 = request.AddressLine2?.Trim(),
                City = request.City.Trim(),
                State = request.State.Trim(),
                StateCode = request.StateCode.Trim(),
                Pincode = request.Pincode.Trim(),
                Phone = request.Phone.Trim(),
                Email = request.Email?.Trim(),
                InvoicePrefix = string.IsNullOrWhiteSpace(request.InvoicePrefix) ? "INV-" : request.InvoicePrefix.Trim(),
                NextInvoiceNumber = 1,
                IsGstRegistered = request.IsGstRegistered,
                AllowNegativeStock = request.AllowNegativeStock
            };

            context.Shops.Add(shop);
            await context.SaveChangesAsync();

            var shopUser = new ShopUser
            {
                ShopId = shop.Id,
                UserId = user.Id,
                Role = RoleType.Owner,
                IsActive = true
            };

            context.ShopUsers.Add(shopUser);
            await context.SaveChangesAsync();

            // Refresh tokens with newly registered Shop as active context
            var tokens = await tokenService.GenerateTokensAsync(
                user,
                shop.Id,
                RoleType.Owner.ToString(),
                deviceId: "registration-session");

            return Results.Ok(new
            {
                ShopId = shop.Id,
                ShopName = shop.Name,
                Role = "Owner",
                Tokens = tokens
            });
        }).RequireAuthorization();

        group.MapPost("/shop/switch", async (
            [FromBody] SwitchShopRequest request,
            ClaimsPrincipal principal,
            IApplicationDbContext context,
            ITokenService tokenService) =>
        {
            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var shopMembership = await context.ShopUsers
                .Include(su => su.Shop)
                .Include(su => su.User)
                .FirstOrDefaultAsync(su => su.UserId == userId && su.ShopId == request.ShopId && su.IsActive);

            if (shopMembership == null || shopMembership.Shop == null || shopMembership.User == null)
                return Results.Forbid();

            var tokens = await tokenService.GenerateTokensAsync(
                shopMembership.User,
                shopMembership.ShopId,
                shopMembership.Role.ToString(),
                request.DeviceId);

            return Results.Ok(new
            {
                ShopId = shopMembership.ShopId,
                ShopName = shopMembership.Shop.Name,
                Role = shopMembership.Role.ToString(),
                Tokens = tokens
            });
        }).RequireAuthorization();

        group.MapGet("/me", async (
            ClaimsPrincipal principal,
            IApplicationDbContext context) =>
        {
            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var user = await context.Users
                .Include(u => u.ShopUsers)
                .ThenInclude(su => su.Shop)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
                return Results.NotFound();

            var shops = user.ShopUsers.Where(su => su.IsActive && su.Shop != null).Select(su => new
            {
                ShopId = su.ShopId,
                ShopName = su.Shop!.Name,
                BusinessType = su.Shop.BusinessType.ToString(),
                Role = su.Role.ToString(),
                su.Shop.IsGstRegistered
            });

            return Results.Ok(new
            {
                user.Id,
                user.PhoneNumber,
                user.FullName,
                user.Email,
                Shops = shops
            });
        }).RequireAuthorization();

        return group;
    }
}

