using System.Collections.Concurrent;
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
public record LogoutRequest(string RefreshToken);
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
    private static readonly ConcurrentDictionary<string, (int FailedCount, DateTime? LockedUntilUtc)> QuickPinAttempts = new();
    private const int MaxQuickPinFailures = 5;
    private static readonly TimeSpan QuickPinLockoutDuration = TimeSpan.FromMinutes(15);

    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/auth").WithTags("Authentication");

        group.MapPost("/otp/send", async (
            [FromBody] SendOtpRequest request,
            IApplicationDbContext context,
            ISmsProvider smsProvider,
            IPasswordHasher passwordHasher,
            IHostEnvironment env,
            IConfiguration configuration) =>
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 10)
                return Results.BadRequest(new { Error = "Valid 10-digit mobile number is required." });

            var normalizedPhone = request.PhoneNumber.Trim();

            // Generate cryptographically secure 6-digit OTP (100000..999999 inclusive)
            var otpNumber = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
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

            bool exposeDevOtp = env.IsDevelopment() && configuration.GetValue<bool>("Auth:EnableDevOtpBypass");

            if (exposeDevOtp)
            {
                return Results.Ok(new
                {
                    Message = "OTP sent successfully.",
                    ExpiresInSeconds = 300,
                    DevOtp = otpNumber
                });
            }

            return Results.Ok(new
            {
                Message = "OTP sent successfully.",
                ExpiresInSeconds = 300
            });
        }).RequireRateLimiting("auth-strict");

        group.MapPost("/otp/verify", async (
            [FromBody] VerifyOtpRequest request,
            IApplicationDbContext context,
            IPasswordHasher passwordHasher,
            ITokenService tokenService,
            IHostEnvironment env,
            IConfiguration configuration) =>
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.OtpCode))
                return Results.BadRequest(new { Error = "Mobile number and OTP code are required." });

            var normalizedPhone = request.PhoneNumber.Trim();
            var deviceId = string.IsNullOrWhiteSpace(request.DeviceId) ? "default-device" : request.DeviceId.Trim();

            var otpRecord = await context.OtpVerifications
                .Where(o => o.PhoneNumber == normalizedPhone && !o.IsVerified)
                .OrderByDescending(o => o.CreatedAtUtc)
                .FirstOrDefaultAsync();

            bool allowMasterOtp = env.IsDevelopment() && configuration.GetValue<bool>("Auth:EnableDevOtpBypass");
            bool isMasterOtp = allowMasterOtp && request.OtpCode.Trim() == "123456";

            if (!isMasterOtp)
            {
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
            }
            else if (otpRecord != null)
            {
                otpRecord.IsVerified = true;
            }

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
            else if (!user.IsActive)
            {
                return Results.Json(new { Error = "User account is deactivated. Contact your shop owner." }, statusCode: StatusCodes.Status403Forbidden);
            }

            // Explicit IgnoreQueryFilters() with strict UserId predicate because user has no shop context yet
            var userShop = await context.ShopUsers
                .IgnoreQueryFilters()
                .Include(su => su.Shop)
                .FirstOrDefaultAsync(su => su.UserId == user.Id && su.IsActive);

            bool autoSeedDemoShop = env.IsDevelopment() && configuration.GetValue<bool>("Auth:AutoSeedDemoShopOnFirstLogin");
            if (userShop == null && autoSeedDemoShop)
            {
                userShop = await SeedDefaultDemoShopAsync(context, user, normalizedPhone);
            }

            var tokenResponse = await tokenService.GenerateTokensAsync(
                user,
                userShop?.ShopId,
                userShop?.Role.ToString(),
                deviceId,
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
        }).RequireRateLimiting("auth-strict");

        group.MapPost("/quick-pin-login", async (
            [FromBody] QuickPinLoginRequest request,
            IApplicationDbContext context,
            IPasswordHasher passwordHasher,
            ITokenService tokenService) =>
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.Pin))
                return Results.BadRequest(new { Error = "Phone number and 4-digit Quick PIN are required." });

            var normalizedPhone = request.PhoneNumber.Trim();
            var deviceId = string.IsNullOrWhiteSpace(request.DeviceId) ? "pos-terminal" : request.DeviceId.Trim();

            if (QuickPinAttempts.TryGetValue(normalizedPhone, out var state) &&
                state.LockedUntilUtc.HasValue &&
                state.LockedUntilUtc.Value > DateTime.UtcNow)
            {
                return Results.Json(
                    new { Error = "Quick PIN temporarily locked due to repeated failed attempts. Try again later or log in with OTP." },
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.PhoneNumber == normalizedPhone && u.IsActive);
            if (user == null || string.IsNullOrEmpty(user.QuickPinHash))
                return Results.BadRequest(new { Error = "Quick PIN not configured or invalid credentials." });

            if (!passwordHasher.VerifyPassword(request.Pin.Trim(), user.QuickPinHash))
            {
                QuickPinAttempts.AddOrUpdate(
                    normalizedPhone,
                    _ => (1, null),
                    (_, prev) =>
                    {
                        var nextCount = prev.FailedCount + 1;
                        return nextCount >= MaxQuickPinFailures
                            ? (nextCount, DateTime.UtcNow.Add(QuickPinLockoutDuration))
                            : (nextCount, null);
                    });

                return Results.BadRequest(new { Error = "Invalid Quick PIN." });
            }

            QuickPinAttempts.TryRemove(normalizedPhone, out _);

            var userShop = await context.ShopUsers
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(su => su.UserId == user.Id && su.IsActive);

            var tokens = await tokenService.GenerateTokensAsync(
                user,
                userShop?.ShopId,
                userShop?.Role.ToString(),
                deviceId);

            return Results.Ok(tokens);
        }).RequireRateLimiting("auth-strict");

        group.MapPost("/refresh", async (
            [FromBody] RefreshTokenRequest request,
            ITokenService tokenService) =>
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken) || string.IsNullOrWhiteSpace(request.DeviceId))
                return Results.BadRequest(new { Error = "RefreshToken and DeviceId are required." });

            var result = await tokenService.RotateRefreshTokenAsync(request.RefreshToken, request.DeviceId);
            if (result.IsFailure)
                return Results.Unauthorized();

            return Results.Ok(result.Value);
        });

        group.MapPost("/logout", async (
            [FromBody] LogoutRequest request,
            ITokenService tokenService) =>
        {
            if (!string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                await tokenService.RevokeTokenFamilyAsync(request.RefreshToken);
            }

            return Results.Ok(new { Message = "Logged out successfully." });
        }).RequireAuthorization();

        group.MapPost("/shop/register", async (
            [FromBody] RegisterShopRequest request,
            ClaimsPrincipal principal,
            IApplicationDbContext context,
            ITokenService tokenService) =>
        {
            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(request.ShopName))
                return Results.BadRequest(new { Error = "Shop name is required." });

            if (string.IsNullOrWhiteSpace(request.AddressLine1) || string.IsNullOrWhiteSpace(request.City) ||
                string.IsNullOrWhiteSpace(request.State) || string.IsNullOrWhiteSpace(request.StateCode) ||
                string.IsNullOrWhiteSpace(request.Pincode) || string.IsNullOrWhiteSpace(request.Phone))
                return Results.BadRequest(new { Error = "Shop address, city, state, state code, pincode, and phone are required." });

            var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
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

            var shopUser = new ShopUser
            {
                ShopId = shop.Id,
                UserId = user.Id,
                Role = RoleType.Owner,
                IsActive = true
            };

            context.Shops.Add(shop);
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

            var deviceId = string.IsNullOrWhiteSpace(request.DeviceId) ? "switch-session" : request.DeviceId.Trim();

            var shopMembership = await context.ShopUsers
                .IgnoreQueryFilters()
                .Include(su => su.Shop)
                .Include(su => su.User)
                .FirstOrDefaultAsync(su => su.UserId == userId && su.ShopId == request.ShopId && su.IsActive);

            if (shopMembership == null || shopMembership.Shop == null || shopMembership.User == null || !shopMembership.User.IsActive)
                return Results.Forbid();

            var tokens = await tokenService.GenerateTokensAsync(
                shopMembership.User,
                shopMembership.ShopId,
                shopMembership.Role.ToString(),
                deviceId);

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
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);

            if (user == null)
                return Results.NotFound();

            var memberships = await context.ShopUsers
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Include(su => su.Shop)
                .Where(su => su.UserId == userId && su.IsActive && su.Shop != null)
                .Select(su => new
                {
                    ShopId = su.ShopId,
                    ShopName = su.Shop!.Name,
                    BusinessType = su.Shop.BusinessType.ToString(),
                    Role = su.Role.ToString(),
                    su.Shop.IsGstRegistered
                })
                .ToListAsync();

            return Results.Ok(new
            {
                user.Id,
                user.PhoneNumber,
                user.FullName,
                user.Email,
                Shops = memberships
            });
        }).RequireAuthorization();

        return group;
    }

    private static async Task<ShopUser> SeedDefaultDemoShopAsync(
        IApplicationDbContext context,
        User user,
        string normalizedPhone)
    {
        var defaultShop = new Shop
        {
            Name = "Shreeji Kirana & General Store",
            BusinessType = BusinessType.KiranaGrocery,
            AddressLine1 = "Shop #12, Market Complex",
            City = "Ahmedabad",
            State = "Gujarat",
            StateCode = "24",
            Pincode = "380001",
            Phone = normalizedPhone,
            InvoicePrefix = "INV-",
            NextInvoiceNumber = 1001,
            IsGstRegistered = true,
            AllowNegativeStock = false
        };

        var userShop = new ShopUser
        {
            ShopId = defaultShop.Id,
            Shop = defaultShop,
            UserId = user.Id,
            Role = RoleType.Owner,
            IsActive = true
        };

        var tax0 = new TaxRate { ShopId = defaultShop.Id, Name = "GST 0%", RatePercentage = 0, CgstRate = 0, SgstRate = 0, IgstRate = 0, IsActive = true };
        var tax5 = new TaxRate { ShopId = defaultShop.Id, Name = "GST 5%", RatePercentage = 5, CgstRate = 2.5m, SgstRate = 2.5m, IgstRate = 5, IsActive = true };
        var tax12 = new TaxRate { ShopId = defaultShop.Id, Name = "GST 12%", RatePercentage = 12, CgstRate = 6, SgstRate = 6, IgstRate = 12, IsActive = true };
        var tax18 = new TaxRate { ShopId = defaultShop.Id, Name = "GST 18%", RatePercentage = 18, CgstRate = 9, SgstRate = 9, IgstRate = 18, IsActive = true };

        var unitPcs = new Unit { ShopId = defaultShop.Id, Name = "Piece", Symbol = "pcs", BaseType = BaseUnitType.Piece, ConversionFactor = 1, IsActive = true };
        var unitKg = new Unit { ShopId = defaultShop.Id, Name = "Kilogram", Symbol = "kg", BaseType = BaseUnitType.Kilogram, ConversionFactor = 1, IsActive = true };
        var unitGram = new Unit { ShopId = defaultShop.Id, Name = "Gram", Symbol = "g", BaseType = BaseUnitType.Gram, ConversionFactor = 0.001m, IsActive = true };
        var unitLtr = new Unit { ShopId = defaultShop.Id, Name = "Liter", Symbol = "L", BaseType = BaseUnitType.Litre, ConversionFactor = 1, IsActive = true };
        var unitMl = new Unit { ShopId = defaultShop.Id, Name = "Milliliter", Symbol = "ml", BaseType = BaseUnitType.Millilitre, ConversionFactor = 0.001m, IsActive = true };
        var unitPkt = new Unit { ShopId = defaultShop.Id, Name = "Packet", Symbol = "pkt", BaseType = BaseUnitType.Packet, ConversionFactor = 1, IsActive = true };
        var unitBox = new Unit { ShopId = defaultShop.Id, Name = "Box", Symbol = "box", BaseType = BaseUnitType.Box, ConversionFactor = 1, IsActive = true };

        var catGroceries = new Category { ShopId = defaultShop.Id, Name = "Groceries & Staples", IsActive = true };
        var catDairy = new Category { ShopId = defaultShop.Id, Name = "Dairy & Bakery", IsActive = true };
        var catSnacks = new Category { ShopId = defaultShop.Id, Name = "Snacks & Beverages", IsActive = true };
        var catPersonal = new Category { ShopId = defaultShop.Id, Name = "Personal Care & Home", IsActive = true };

        var products = new List<Product>
        {
            new() { ShopId = defaultShop.Id, CategoryId = catGroceries.Id, UnitId = unitPcs.Id, TaxRateId = tax5.Id, Name = "Aashirvaad Shudh Chakki Atta 5kg", Barcode = "8901030383794", Sku = "ATTA-AASH-5KG", Brand = "Aashirvaad", HsnCode = "1101", PurchasePrice = 215.0m, SellingPrice = 245.0m, Mrp = 260.0m, CurrentStock = 25.0m, MinStockAlertLevel = 5.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catGroceries.Id, UnitId = unitPcs.Id, TaxRateId = tax0.Id, Name = "Tata Salt Vacuum Evaporated 1kg", Barcode = "8901058852890", Sku = "SALT-TATA-1KG", Brand = "Tata", HsnCode = "2501", PurchasePrice = 22.0m, SellingPrice = 28.0m, Mrp = 28.0m, CurrentStock = 120.0m, MinStockAlertLevel = 20.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catDairy.Id, UnitId = unitPcs.Id, TaxRateId = tax12.Id, Name = "Amul Butter 500g", Barcode = "8901262010058", Sku = "BUTTER-AMUL-500G", Brand = "Amul", HsnCode = "0405", PurchasePrice = 248.0m, SellingPrice = 275.0m, Mrp = 285.0m, CurrentStock = 3.0m, MinStockAlertLevel = 8.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catGroceries.Id, UnitId = unitLtr.Id, TaxRateId = tax5.Id, Name = "Fortune Sunlite Refined Sunflower Oil 1L", Barcode = "8906007280014", Sku = "OIL-FORT-1L", Brand = "Fortune", HsnCode = "1512", PurchasePrice = 142.0m, SellingPrice = 160.0m, Mrp = 175.0m, CurrentStock = 18.0m, MinStockAlertLevel = 8.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catGroceries.Id, UnitId = unitKg.Id, TaxRateId = tax5.Id, Name = "India Gate Basmati Rice Premium", Barcode = "8906004990145", Sku = "RICE-IG-KG", Brand = "India Gate", HsnCode = "1006", PurchasePrice = 88.0m, SellingPrice = 110.0m, Mrp = 120.0m, CurrentStock = 45.5m, MinStockAlertLevel = 10.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catSnacks.Id, UnitId = unitPcs.Id, TaxRateId = tax12.Id, Name = "Maggi 2-Minute Masala Noodles 4-Pack", Barcode = "8901058857413", Sku = "MAGGI-4PK", Brand = "Nestle", HsnCode = "1902", PurchasePrice = 44.0m, SellingPrice = 52.0m, Mrp = 56.0m, CurrentStock = 40.0m, MinStockAlertLevel = 10.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catSnacks.Id, UnitId = unitPcs.Id, TaxRateId = tax18.Id, Name = "Parle-G Gold Biscuits 1kg", Barcode = "8901719114251", Sku = "PARLE-G-1KG", Brand = "Parle", HsnCode = "1905", PurchasePrice = 102.0m, SellingPrice = 120.0m, Mrp = 130.0m, CurrentStock = 30.0m, MinStockAlertLevel = 8.0m, IsActive = true },
            new() { ShopId = defaultShop.Id, CategoryId = catPersonal.Id, UnitId = unitPcs.Id, TaxRateId = tax18.Id, Name = "Dettol Original Bathing Soap 125g", Barcode = "8901396312140", Sku = "DETTOL-125G", Brand = "Dettol", HsnCode = "3401", PurchasePrice = 48.0m, SellingPrice = 58.0m, Mrp = 65.0m, CurrentStock = 4.0m, MinStockAlertLevel = 10.0m, IsActive = true }
        };

        context.Shops.Add(defaultShop);
        context.ShopUsers.Add(userShop);
        context.TaxRates.AddRange(tax0, tax5, tax12, tax18);
        context.Units.AddRange(unitPcs, unitKg, unitGram, unitLtr, unitMl, unitPkt, unitBox);
        context.Categories.AddRange(catGroceries, catDairy, catSnacks, catPersonal);
        context.Products.AddRange(products);
        await context.SaveChangesAsync();

        return userShop;
    }
}
