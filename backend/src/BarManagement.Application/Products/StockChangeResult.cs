using BarManagement.Domain.Products;

namespace BarManagement.Application.Products;

public enum StockChangeStatus
{
    Applied,
    AlreadyApplied,
    ProductNotFound,
    InsufficientStock,
    QuantityLimitExceeded,
    OperationIdConflict
}

public sealed record StockChangeResult(
    StockChangeStatus Status,
    StockMovement? Movement = null,
    int? CurrentQuantity = null);
