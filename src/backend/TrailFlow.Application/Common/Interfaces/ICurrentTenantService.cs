namespace TrailFlow.Application.Common.Interfaces;

public interface ICurrentTenantService
{
    Guid? ShopId { get; }
    Guid? UserId { get; }
    string? Role { get; }
    bool HasShopContext => ShopId.HasValue && ShopId.Value != Guid.Empty;
}

