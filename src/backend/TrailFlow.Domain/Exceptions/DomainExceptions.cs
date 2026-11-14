namespace TrailFlow.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
    public DomainException(string message, Exception innerException) : base(message, innerException) { }
}

public class InsufficientStockException : DomainException
{
    public Guid ProductId { get; }
    public decimal RequestedQuantity { get; }
    public decimal AvailableStock { get; }

    public InsufficientStockException(Guid productId, decimal requestedQuantity, decimal availableStock)
        : base($"Insufficient stock for product '{productId}'. Requested: {requestedQuantity}, Available: {availableStock}.")
    {
        ProductId = productId;
        RequestedQuantity = requestedQuantity;
        AvailableStock = availableStock;
    }
}

public class EntityNotFoundException : DomainException
{
    public EntityNotFoundException(string entityName, object key)
        : base($"Entity '{entityName}' with identifier '{key}' was not found.") { }
}

public class UnauthorizedShopAccessException : DomainException
{
    public UnauthorizedShopAccessException(Guid shopId, Guid userId)
        : base($"User '{userId}' is not authorized to access Shop '{shopId}'.") { }
}

