using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed class CreateProductRequest : IValidatableObject
{
    [Required]
    [RegularExpression(@".*\S.*", ErrorMessage = "O nome não pode ficar vazio.")]
    public string? Name { get; init; }

    [Required]
    [Range(0, int.MaxValue)]
    public int? Quantity { get; init; }

    [Required]
    public decimal? SalePrice { get; init; }

    [Required]
    public ProductType? Type { get; init; }

    public string? ImageUrl { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SalePrice is <= 0)
        {
            yield return new ValidationResult(
                "O preço de venda precisa ser maior que zero.",
                [nameof(SalePrice)]);
        }

        if (!Product.IsValidImageUrl(ImageUrl, out var imageError))
        {
            yield return new ValidationResult(imageError!, [nameof(ImageUrl)]);
        }
    }
}
