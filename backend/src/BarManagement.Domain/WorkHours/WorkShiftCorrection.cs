namespace BarManagement.Domain.WorkHours;

public sealed class WorkShiftCorrection
{
    private WorkShiftCorrection()
    {
        Reason = string.Empty;
    }

    private WorkShiftCorrection(
        Guid shiftId,
        Guid? intervalId,
        string fieldName,
        string? previousValue,
        string? newValue,
        Guid correctedByUserId,
        string reason,
        Guid operationId)
    {
        if (shiftId == Guid.Empty ||
            correctedByUserId == Guid.Empty ||
            operationId == Guid.Empty)
        {
            throw new ArgumentException("Turno, autor e operacao sao obrigatorios.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        Id = Guid.NewGuid();
        ShiftId = shiftId;
        IntervalId = intervalId;
        FieldName = fieldName.Trim();
        PreviousValue = previousValue;
        NewValue = newValue;
        CorrectedByUserId = correctedByUserId;
        Reason = reason.Trim();
        OperationId = operationId;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }

    public Guid ShiftId { get; private set; }

    public Guid? IntervalId { get; private set; }

    public string FieldName { get; private set; } = string.Empty;

    public string? PreviousValue { get; private set; }

    public string? NewValue { get; private set; }

    public Guid CorrectedByUserId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid OperationId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static WorkShiftCorrection Create(
        Guid shiftId,
        Guid? intervalId,
        string fieldName,
        string? previousValue,
        string? newValue,
        Guid correctedByUserId,
        string reason,
        Guid operationId)
    {
        return new WorkShiftCorrection(
            shiftId,
            intervalId,
            fieldName,
            previousValue,
            newValue,
            correctedByUserId,
            reason,
            operationId);
    }
}
