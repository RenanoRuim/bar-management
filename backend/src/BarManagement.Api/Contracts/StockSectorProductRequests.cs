using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed class CreateSectorProductRequest : IValidatableObject
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Name { get; init; }

    [Required]
    [Range(0, int.MaxValue)]
    public int? Quantity { get; init; }

    public decimal? SalePrice { get; init; }

    public ProductType? Type { get; init; }

    public string? ImageUrl { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SalePrice is <= 0)
        {
            yield return new ValidationResult(
                "O preço de venda precisa ser maior que zero quando informado.",
                [nameof(SalePrice)]);
        }

        if (!Product.IsValidImageUrl(ImageUrl, out var imageError))
        {
            yield return new ValidationResult(imageError!, [nameof(ImageUrl)]);
        }
    }
}

public sealed class UpdateSectorProductRequest : IValidatableObject
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Name { get; init; }

    public decimal? SalePrice { get; init; }

    public ProductType? Type { get; init; }

    public string? ImageUrl { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SalePrice is <= 0)
        {
            yield return new ValidationResult(
                "O preço de venda precisa ser maior que zero quando informado.",
                [nameof(SalePrice)]);
        }

        if (!Product.IsValidImageUrl(ImageUrl, out var imageError))
        {
            yield return new ValidationResult(imageError!, [nameof(ImageUrl)]);
        }
    }
}

public sealed class ReviewInternalConsumptionRequest
{
    [Required]
    public bool? Approved { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }
}

public sealed class CompensatingStockRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    public Guid? CompensatesMovementId { get; init; }

    [Required]
    public int? Delta { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Justification { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty || CompensatesMovementId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Os identificadores não podem ser vazios.",
                [nameof(OperationId), nameof(CompensatesMovementId)]);
        }

        if (Delta is 0 or int.MinValue)
        {
            yield return new ValidationResult(
                "O ajuste deve ser diferente de zero e não pode exceder os limites suportados.",
                [nameof(Delta)]);
        }
    }
}
