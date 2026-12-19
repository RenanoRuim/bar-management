using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.Finance;

namespace BarManagement.Api.Contracts;

public sealed class CreateFinancialCategoryRequest
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Name { get; init; }

    [Required]
    public FinancialCategoryKind? Kind { get; init; }
}

public sealed class UpdateFinancialCategoryRequest
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Name { get; init; }
}

public sealed class CreatePayableRequest : IValidatableObject
{
    [Required]
    public Guid? CategoryId { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Description { get; init; }

    [Required]
    public decimal? Amount { get; init; }

    [Required]
    public DateTime? CompetenceDateUtc { get; init; }

    [Required]
    public DateTime? DueDateUtc { get; init; }

    public string? Supplier { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount is <= 0)
        {
            yield return new ValidationResult(
                "O valor deve ser maior que zero.",
                [nameof(Amount)]);
        }

        if (CategoryId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Categoria invalida.",
                [nameof(CategoryId)]);
        }

        if (DueDateUtc is not null &&
            CompetenceDateUtc is not null &&
            FinancialEntry.ToSaoPauloDate(DueDateUtc.Value) <
            FinancialEntry.ToSaoPauloDate(CompetenceDateUtc.Value))
        {
            yield return new ValidationResult(
                "A data de vencimento nao pode ser anterior a competencia.",
                [nameof(DueDateUtc)]);
        }
    }
}

public sealed class RegisterFinancialPaymentRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    public decimal? Amount { get; init; }

    [Required]
    public PaymentMethod? Method { get; init; }

    [Required]
    public DateTime? PaidAtUtc { get; init; }

    public string? Note { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount is <= 0)
        {
            yield return new ValidationResult(
                "O valor do pagamento deve ser maior que zero.",
                [nameof(Amount)]);
        }

        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "O identificador da operacao nao pode estar vazio.",
                [nameof(OperationId)]);
        }

        if (Method is not null && !Enum.IsDefined(Method.Value))
        {
            yield return new ValidationResult(
                "Forma de pagamento invalida.",
                [nameof(Method)]);
        }
    }
}

public sealed class AdjustFinancialEntryRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    public decimal? AmountDelta { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "O identificador da operacao nao pode estar vazio.",
                [nameof(OperationId)]);
        }

        if (AmountDelta == 0)
        {
            yield return new ValidationResult(
                "O ajuste nao pode ser zero.",
                [nameof(AmountDelta)]);
        }
    }
}

public sealed class CancelFinancialEntryRequest
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }
}

public sealed class EstornarPaymentRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "O identificador da operacao nao pode estar vazio.",
                [nameof(OperationId)]);
        }
    }
}

public sealed record FinancialCategoryResponse(
    Guid Id,
    string Name,
    FinancialCategoryKind Kind,
    bool IsActive);

public sealed record FinancialPaymentResponse(
    Guid Id,
    Guid EntryId,
    Guid OperationId,
    decimal Amount,
    PaymentMethod Method,
    DateTime PaidAtUtc,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    FinancialPaymentStatus Status,
    DateTime? EstornadoAtUtc,
    Guid? EstornadoByUserId,
    string? EstornoReason,
    Guid? EstornoOperationId,
    string? Note);

public sealed record FinancialEntryAdjustmentResponse(
    Guid Id,
    Guid OperationId,
    decimal AmountDelta,
    string Reason,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId);

public sealed record FinancialEntryResponse(
    Guid Id,
    FinancialEntryKind Kind,
    Guid CategoryId,
    string CategoryName,
    string Description,
    decimal Amount,
    decimal AdjustedAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateTime CompetenceDateUtc,
    DateTime DueDateUtc,
    FinancialEntryStatus Status,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    DateTime? UpdatedAtUtc,
    Guid? UpdatedByUserId,
    DateTime? CancelledAtUtc,
    Guid? CancelledByUserId,
    string? CancellationReason,
    Guid? SaleId,
    string? Supplier,
    IReadOnlyList<FinancialPaymentResponse> Payments,
    IReadOnlyList<FinancialEntryAdjustmentResponse> Adjustments);
