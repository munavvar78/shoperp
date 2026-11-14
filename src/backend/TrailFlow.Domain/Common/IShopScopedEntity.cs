namespace TrailFlow.Domain.Common;

public interface IShopScopedEntity
{
    Guid ShopId { get; set; }
}

