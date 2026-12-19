namespace BarManagement.Domain.Finance;

public sealed class FinancialEntryAdjustment
{
    private FinancialEntryAdjustment()
    {
        Reason = string.Empty;
    }

    private FinancialEntryAdjustment(
        Guid entryId,
        Guid operationId,
        decimal amountDelta,
        string reason,
        Guid createdByUserId)
    {
        if (entryId == Guid.Empty ||
            operationId == Guid.Empty ||
            createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("Lancamento, operacao e usuario sao obrigatorios.");
        }

        if (amountDelta == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountDelta), "O ajuste nao pode ser zero.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Id = Guid.NewGuid();
        EntryId = entryId;
        OperationId = operationId;
        AmountDelta = decimal.Round(amountDelta, 2, MidpointRounding.AwayFromZero);
        Reason = reason.Trim();
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public Guid EntryId { get; private set; }

    public Guid OperationId { get; private set; }

    public decimal AmountDelta { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public static FinancialEntryAdjustment Create(
        Guid entryId,
        Guid operationId,
        decimal amountDelta,
        string reason,
        Guid createdByUserId)
    {
        return new FinancialEntryAdjustment(
            entryId,
            operationId,
            amountDelta,
            reason,
            createdByUserId);
    }
}
