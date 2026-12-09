using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed record StockChangeResponse(
    Guid Id,
    Guid OperationId,
    Guid ProductId,
    StockMovementType Type,
    int Quantity,
    int QuantityAfter,
    DateTime CreatedAtUtc,
    bool Replayed,
    StockExitReason? ExitReason = null,
    Guid? CompensatesMovementId = null,
    string? Justification = null);
