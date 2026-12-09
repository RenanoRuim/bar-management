using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.Orders;

namespace BarManagement.Api.Contracts;

public sealed class CreateTableRequest
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Name { get; init; }
}

public sealed class MenuDishRequest : IValidatableObject
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Name { get; init; }

    [Required]
    public decimal? SalePrice { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SalePrice is <= 0)
        {
            yield return new ValidationResult(
                "O preço do prato deve ser maior que zero.",
                [nameof(SalePrice)]);
        }
    }
}

public sealed class AddOrderItemRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    public Guid? ProductId { get; init; }

    public Guid? MenuDishId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? Quantity { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "O identificador da operação não pode estar vazio.",
                [nameof(OperationId)]);
        }

        if ((ProductId is null) == (MenuDishId is null))
        {
            yield return new ValidationResult(
                "Informe exatamente um produto do Bar ou um prato.",
                [nameof(ProductId), nameof(MenuDishId)]);
        }
    }
}

public sealed class ReduceOrderItemRequest
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? Quantity { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }
}

public sealed class ReviewSaleRequest
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }
}

public sealed record RestaurantTableResponse(Guid Id, string Name);

public sealed record OrderItemAdjustmentResponse(
    Guid Id,
    Guid OperationId,
    int QuantityDelta,
    string Reason,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId);

public sealed record OrderItemResponse(
    Guid Id,
    Guid? ProductId,
    Guid? MenuDishId,
    Guid? StockMovementId,
    Guid OperationId,
    string Name,
    int QuantityAdded,
    int QuantityRemaining,
    decimal UnitPrice,
    decimal Subtotal,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    IReadOnlyList<OrderItemAdjustmentResponse> Adjustments);

public sealed record DiningOrderResponse(
    Guid Id,
    Guid TableId,
    string TableName,
    DiningOrderStatus Status,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    DateTime? ClosedAtUtc,
    Guid? ClosedByUserId,
    decimal Total,
    IReadOnlyList<OrderItemResponse> Items);

public sealed record MenuDishResponse(
    Guid Id,
    string Name,
    decimal SalePrice,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    DateTime? UpdatedAtUtc,
    Guid? UpdatedByUserId);

public sealed record SaleResponse(
    Guid Id,
    Guid OrderId,
    Guid TableId,
    string TableName,
    decimal Total,
    SaleStatus Status,
    DateTime CreatedAtUtc,
    Guid ClosedByUserId,
    DateTime? ReviewedAtUtc,
    Guid? ReviewedByUserId,
    string? ReviewReason,
    IReadOnlyList<OrderItemResponse> Items);
