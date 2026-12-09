using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed record InternalConsumptionReviewResponse(
    Guid Id,
    Guid MovementId,
    Guid ProductId,
    int Quantity,
    int QuantityAfter,
    DateTime CreatedAtUtc,
    Guid? CreatedByUserId,
    InternalConsumptionReviewStatus Status,
    DateTime? ReviewedAtUtc,
    Guid? ReviewedByUserId,
    string? ReviewReason);
