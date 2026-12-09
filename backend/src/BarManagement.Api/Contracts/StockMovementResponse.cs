using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed record StockMovementResponse(
    Guid Id,
    Guid OperationId,
    Guid ProductId,
    StockMovementType Type,
    int Quantity,
    int QuantityAfter,
    DateTime CreatedAtUtc,
    Guid? CreatedByUserId,
    StockExitReason? ExitReason = null,
    Guid? CompensatesMovementId = null,
    string? Justification = null);
