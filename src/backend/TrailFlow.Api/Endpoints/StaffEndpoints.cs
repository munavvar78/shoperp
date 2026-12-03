using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Api.Filters;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Domain.Entities;
using TrailFlow.Domain.Enums;

namespace TrailFlow.Api.Endpoints;

public record StaffMemberDto(
    Guid UserId,
    string PhoneNumber,
    string FullName,
    string? Email,
    RoleType Role,
    bool IsActive,
    bool HasQuickPin,
    DateTime CreatedAtUtc
);

public record InviteStaffRequest(
    string PhoneNumber,
    string FullName,
    RoleType Role,
    string? Email = null,
    string? PermissionsJson = null
);

public record UpdateStaffRoleRequest(
    RoleType Role,
    bool? IsActive = null,
    string? PermissionsJson = null
);

public record SetStaffQuickPinRequest(
    string QuickPin
);

public record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string Action,
    string EntityName,
    Guid EntityId,
    string? OldValuesJson,
    string? NewValuesJson,
    DateTime CreatedAtUtc
);

public static class StaffEndpoints
{
    public static void MapStaffEndpoints(this IEndpointRouteBuilder app)
    {
        var staffGroup = app.MapGroup("/api/v1/staff")
            .WithTags("Staff & Permissions")
            .RequireAuthorization()
            .AddEndpointFilter<RequireShopContextEndpointFilter>();

        // 1. List staff for current active shop (Owner / Manager)
        staffGroup.MapGet("/", async (
            IApplicationDbContext dbContext,
            ICurrentTenantService tenantService) =>
        {
            var shopUsers = await dbContext.ShopUsers
                .AsNoTracking()
                .Include(su => su.User)
                .Where(su => su.ShopId == tenantService.ShopId)
                .OrderBy(su => su.CreatedAtUtc)
                .ToListAsync();

            var result = shopUsers.Select(su => new StaffMemberDto(
                su.UserId,
                su.User?.PhoneNumber ?? string.Empty,
                su.User?.FullName ?? string.Empty,
                su.User?.Email,
                su.Role,
                su.IsActive,
                !string.IsNullOrEmpty(su.User?.QuickPinHash),
                su.CreatedAtUtc
            )).ToList();

            return Results.Ok(result);
        }).RequireAuthorization("RequireManagerOrAbove");

        // 2. Add / Invite staff member (Owner only)
        staffGroup.MapPost("/", async (
            InviteStaffRequest request,
            IApplicationDbContext dbContext,
            ICurrentTenantService tenantService,
            IPasswordHasher passwordHasher) =>
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.FullName))
            {
                return Results.BadRequest(new { error = "Phone number and full name are required." });
            }

            var shopId = tenantService.ShopId!.Value;
            var normalizedPhone = request.PhoneNumber.Trim();

            var user = await dbContext.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == normalizedPhone);

            if (user == null)
            {
                user = new User
                {
                    PhoneNumber = normalizedPhone,
                    FullName = request.FullName.Trim(),
                    Email = request.Email?.Trim(),
                    PasswordHash = passwordHasher.HashPassword(Guid.NewGuid().ToString("N")),
                    IsActive = true
                };
                dbContext.Users.Add(user);
            }

            var existingMembership = await dbContext.ShopUsers
                .FirstOrDefaultAsync(su => su.ShopId == shopId && su.UserId == user.Id);

            if (existingMembership != null)
            {
                if (!existingMembership.IsActive)
                {
                    existingMembership.IsActive = true;
                    existingMembership.Role = request.Role;
                    existingMembership.PermissionsJson = request.PermissionsJson;

                    dbContext.AuditLogs.Add(new AuditLog
                    {
                        ShopId = shopId,
                        UserId = tenantService.UserId,
                        Action = "STAFF_REACTIVATED",
                        EntityName = nameof(ShopUser),
                        EntityId = existingMembership.Id,
                        NewValuesJson = JsonSerializer.Serialize(new { TargetUserId = user.Id, Role = request.Role.ToString(), IsActive = true })
                    });

                    await dbContext.SaveChangesAsync();
                    return Results.Ok(new { message = "Staff member re-activated.", userId = user.Id });
                }
                return Results.Conflict(new { error = "User is already a staff member in this shop." });
            }

            var shopUser = new ShopUser
            {
                ShopId = shopId,
                UserId = user.Id,
                Role = request.Role,
                IsActive = true,
                PermissionsJson = request.PermissionsJson
            };

            dbContext.ShopUsers.Add(shopUser);

            dbContext.AuditLogs.Add(new AuditLog
            {
                ShopId = shopId,
                UserId = tenantService.UserId,
                Action = "STAFF_INVITED",
                EntityName = nameof(ShopUser),
                EntityId = shopUser.Id,
                NewValuesJson = JsonSerializer.Serialize(new { TargetUserId = user.Id, Role = request.Role.ToString(), Phone = normalizedPhone })
            });

            await dbContext.SaveChangesAsync();

            return Results.Created($"/api/v1/staff/{user.Id}", new
            {
                userId = user.Id,
                phoneNumber = user.PhoneNumber,
                fullName = user.FullName,
                role = shopUser.Role
            });
        }).RequireAuthorization("RequireShopOwner");

        // 3. Update staff role & status (Owner only, protects sole active Owner)
        staffGroup.MapPut("/{userId:guid}/role", async (
            Guid userId,
            UpdateStaffRoleRequest request,
            IApplicationDbContext dbContext,
            ICurrentTenantService tenantService) =>
        {
            var shopId = tenantService.ShopId!.Value;
            var shopUser = await dbContext.ShopUsers
                .FirstOrDefaultAsync(su => su.ShopId == shopId && su.UserId == userId);

            if (shopUser == null)
            {
                return Results.NotFound(new { error = "Staff member not found in this shop." });
            }

            // Invariant: Cannot demote or deactivate the sole active Owner of a shop
            bool isLeavingOwnerRole = shopUser.Role == RoleType.Owner && shopUser.IsActive &&
                                      (request.Role != RoleType.Owner || request.IsActive == false);

            if (isLeavingOwnerRole)
            {
                var ownerCount = await dbContext.ShopUsers
                    .CountAsync(su => su.ShopId == shopId && su.Role == RoleType.Owner && su.IsActive);

                if (ownerCount <= 1)
                {
                    return Results.BadRequest(new { error = "Cannot demote or deactivate the only active Owner of the shop." });
                }
            }

            var oldRole = shopUser.Role;
            var oldActive = shopUser.IsActive;

            shopUser.Role = request.Role;
            if (request.IsActive.HasValue)
            {
                shopUser.IsActive = request.IsActive.Value;
            }
            if (request.PermissionsJson != null)
            {
                shopUser.PermissionsJson = request.PermissionsJson;
            }

            dbContext.AuditLogs.Add(new AuditLog
            {
                ShopId = shopId,
                UserId = tenantService.UserId,
                Action = "STAFF_ROLE_UPDATED",
                EntityName = nameof(ShopUser),
                EntityId = shopUser.Id,
                OldValuesJson = JsonSerializer.Serialize(new { TargetUserId = userId, Role = oldRole.ToString(), IsActive = oldActive }),
                NewValuesJson = JsonSerializer.Serialize(new { TargetUserId = userId, Role = shopUser.Role.ToString(), IsActive = shopUser.IsActive })
            });

            await dbContext.SaveChangesAsync();

            return Results.Ok(new
            {
                message = "Staff role updated successfully.",
                userId = shopUser.UserId,
                role = shopUser.Role,
                isActive = shopUser.IsActive
            });
        }).RequireAuthorization("RequireShopOwner");

        // 4. Revoke / Remove staff member (Owner only, cannot remove sole Owner)
        staffGroup.MapDelete("/{userId:guid}", async (
            Guid userId,
            IApplicationDbContext dbContext,
            ICurrentTenantService tenantService) =>
        {
            var shopId = tenantService.ShopId!.Value;
            var shopUser = await dbContext.ShopUsers
                .FirstOrDefaultAsync(su => su.ShopId == shopId && su.UserId == userId);

            if (shopUser == null)
            {
                return Results.NotFound(new { error = "Staff member not found in this shop." });
            }

            if (shopUser.Role == RoleType.Owner && shopUser.IsActive)
            {
                var ownerCount = await dbContext.ShopUsers
                    .CountAsync(su => su.ShopId == shopId && su.Role == RoleType.Owner && su.IsActive);

                if (ownerCount <= 1)
                {
                    return Results.BadRequest(new { error = "Cannot remove the only Owner of the shop." });
                }
            }

            shopUser.IsActive = false;

            dbContext.AuditLogs.Add(new AuditLog
            {
                ShopId = shopId,
                UserId = tenantService.UserId,
                Action = "STAFF_REVOKED",
                EntityName = nameof(ShopUser),
                EntityId = shopUser.Id,
                NewValuesJson = JsonSerializer.Serialize(new { TargetUserId = userId, IsActive = false })
            });

            await dbContext.SaveChangesAsync();

            return Results.Ok(new { message = "Staff member access revoked successfully." });
        }).RequireAuthorization("RequireShopOwner");

        // 5. Configure Quick PIN for Cashier Terminal Login (STRICTLY scoped to active shop staff!)
        staffGroup.MapPost("/{userId:guid}/quick-pin", async (
            Guid userId,
            SetStaffQuickPinRequest request,
            IApplicationDbContext dbContext,
            ICurrentTenantService tenantService,
            IPasswordHasher passwordHasher) =>
        {
            if (string.IsNullOrWhiteSpace(request.QuickPin) || request.QuickPin.Length != 4 || !request.QuickPin.All(char.IsDigit))
            {
                return Results.BadRequest(new { error = "Quick PIN must be exactly 4 digits." });
            }

            var shopId = tenantService.ShopId!.Value;

            // Cross-tenant security check: target user MUST be an active staff member of caller's active shop
            var membership = await dbContext.ShopUsers
                .Include(su => su.User)
                .FirstOrDefaultAsync(su => su.ShopId == shopId && su.UserId == userId && su.IsActive);

            if (membership == null || membership.User == null)
            {
                return Results.NotFound(new { error = "Active staff member not found in this shop." });
            }

            // Use unified IPasswordHasher so Quick PIN matches AuthEndpoints verification (BCrypt EnhancedHash)
            membership.User.QuickPinHash = passwordHasher.HashPassword(request.QuickPin);

            dbContext.AuditLogs.Add(new AuditLog
            {
                ShopId = shopId,
                UserId = tenantService.UserId,
                Action = "QUICK_PIN_CONFIGURED",
                EntityName = nameof(User),
                EntityId = membership.User.Id,
                NewValuesJson = JsonSerializer.Serialize(new { TargetUserId = userId })
            });

            await dbContext.SaveChangesAsync();

            return Results.Ok(new { message = "Quick PIN updated successfully." });
        }).RequireAuthorization("RequireManagerOrAbove");

        // 6. View Activity / Audit Logs for sensitive operations (Owner / Manager)
        staffGroup.MapGet("/audit-logs", async (
            IApplicationDbContext dbContext,
            ICurrentTenantService tenantService,
            int page = 1,
            int pageSize = 50) =>
        {
            var safePage = Math.Max(1, page);
            var safePageSize = Math.Clamp(pageSize, 1, 100);

            var query = dbContext.AuditLogs
                .AsNoTracking()
                .Where(a => a.ShopId == tenantService.ShopId)
                .OrderByDescending(a => a.CreatedAtUtc);

            var totalCount = await query.CountAsync();
            var logs = await query
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .Select(a => new AuditLogDto(
                    a.Id,
                    a.UserId,
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.OldValuesJson,
                    a.NewValuesJson,
                    a.CreatedAtUtc
                ))
                .ToListAsync();

            return Results.Ok(new
            {
                totalCount,
                page = safePage,
                pageSize = safePageSize,
                items = logs
            });
        }).RequireAuthorization("RequireManagerOrAbove");
    }
}
