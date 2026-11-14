using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using TrailFlow.Application.Common.Interfaces;

namespace TrailFlow.Infrastructure.Services;

public class CurrentTenantService : ICurrentTenantService
{
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private Guid? _explicitShopId;
    private Guid? _explicitUserId;
    private string? _explicitRole;

    public CurrentTenantService(IHttpContextAccessor? httpContextAccessor = null)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? ShopId
    {
        get
        {
            if (_explicitShopId.HasValue)
                return _explicitShopId;

            var user = _httpContextAccessor?.HttpContext?.User;
            var shopIdClaim = user?.FindFirst("shop_id")?.Value ?? user?.FindFirst("shopId")?.Value;

            if (Guid.TryParse(shopIdClaim, out var parsedShopId))
                return parsedShopId;

            return null;
        }
    }

    public Guid? UserId
    {
        get
        {
            if (_explicitUserId.HasValue)
                return _explicitUserId;

            var user = _httpContextAccessor?.HttpContext?.User;
            var userIdClaim = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user?.FindFirst("sub")?.Value;

            if (Guid.TryParse(userIdClaim, out var parsedUserId))
                return parsedUserId;

            return null;
        }
    }

    public string? Role
    {
        get
        {
            if (!string.IsNullOrEmpty(_explicitRole))
                return _explicitRole;

            return _httpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.Role)?.Value;
        }
    }

    public void SetTenant(Guid shopId, Guid? userId = null, string? role = null)
    {
        _explicitShopId = shopId;
        _explicitUserId = userId;
        _explicitRole = role;
    }

    public void Clear()
    {
        _explicitShopId = null;
        _explicitUserId = null;
        _explicitRole = null;
    }
}

