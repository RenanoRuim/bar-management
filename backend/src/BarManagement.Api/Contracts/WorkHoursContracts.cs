using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.WorkHours;

namespace BarManagement.Api.Contracts;

public sealed class WorkHoursMarkRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    public DateTime? AtUtc { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "OperationId obrigatorio.",
                [nameof(OperationId)]);
        }

        if (AtUtc is not null && AtUtc.Value.Kind != DateTimeKind.Utc)
        {
            yield return new ValidationResult(
                "O instante deve estar em UTC.",
                [nameof(AtUtc)]);
        }
    }
}

public sealed class CorrectWorkShiftRequest : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    public Guid? IntervalId { get; init; }

    public DateTime? StartedAtUtc { get; init; }

    public DateTime? EndedAtUtc { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? Reason { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "OperationId obrigatorio.",
                [nameof(OperationId)]);
        }

        if (StartedAtUtc is not null && StartedAtUtc.Value.Kind != DateTimeKind.Utc)
        {
            yield return new ValidationResult(
                "StartedAtUtc deve estar em UTC.",
                [nameof(StartedAtUtc)]);
        }

        if (EndedAtUtc is not null && EndedAtUtc.Value.Kind != DateTimeKind.Utc)
        {
            yield return new ValidationResult(
                "EndedAtUtc deve estar em UTC.",
                [nameof(EndedAtUtc)]);
        }

        if (StartedAtUtc is not null &&
            EndedAtUtc is not null &&
            EndedAtUtc.Value < StartedAtUtc.Value)
        {
            yield return new ValidationResult(
                "O fim nao pode ser anterior ao inicio.",
                [nameof(EndedAtUtc)]);
        }
    }
}

public sealed record WorkIntervalResponse(
    Guid Id,
    Guid OperationId,
    DateTime StartedAtUtc,
    DateTime? EndedAtUtc,
    Guid? EndOperationId,
    double BreakMinutes);

public sealed record WorkShiftCorrectionResponse(
    Guid Id,
    Guid? IntervalId,
    string FieldName,
    string? PreviousValue,
    string? NewValue,
    Guid CorrectedByUserId,
    string Reason,
    Guid OperationId,
    DateTime CreatedAtUtc);

public sealed record WorkShiftResponse(
    Guid Id,
    Guid EmployeeUserId,
    Guid OperationId,
    DateTime StartedAtUtc,
    DateTime? EndedAtUtc,
    Guid? EndOperationId,
    WorkShiftStatus Status,
    double GrossMinutes,
    double BreakMinutes,
    double NetMinutes,
    IReadOnlyList<WorkIntervalResponse> Intervals,
    IReadOnlyList<WorkShiftCorrectionResponse> Corrections,
    string? EmployeeEmail = null);
