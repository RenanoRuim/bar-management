using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed class StockChangeRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? Quantity { get; init; }

    public StockExitReason? Reason { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "O identificador da operação não pode estar vazio.",
                [nameof(OperationId)]);
        }
    }
}
