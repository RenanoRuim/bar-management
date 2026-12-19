namespace BarManagement.Domain.Finance;

public sealed class FinancialPayment
{
    private FinancialPayment()
    {
        Note = null;
    }

    private FinancialPayment(
        Guid entryId,
        Guid operationId,
        decimal amount,
        PaymentMethod method,
        DateTime paidAtUtc,
        Guid createdByUserId,
        string? note)
    {
        if (entryId == Guid.Empty ||
            operationId == Guid.Empty ||
            createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("Lancamento, operacao e usuario sao obrigatorios.");
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "O pagamento deve ser positivo.");
        }

        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method), "Forma de pagamento invalida.");
        }

        Id = Guid.NewGuid();
        EntryId = entryId;
        OperationId = operationId;
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        Method = method;
        PaidAtUtc = paidAtUtc.Kind switch
        {
            DateTimeKind.Utc => paidAtUtc,
            DateTimeKind.Local => paidAtUtc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(paidAtUtc, DateTimeKind.Utc)
        };
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
        Status = FinancialPaymentStatus.Confirmado;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public Guid Id { get; private set; }

    public Guid EntryId { get; private set; }

    public Guid OperationId { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentMethod Method { get; private set; }

    public DateTime PaidAtUtc { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public FinancialPaymentStatus Status { get; private set; }

    public DateTime? EstornadoAtUtc { get; private set; }

    public Guid? EstornadoByUserId { get; private set; }

    public string? EstornoReason { get; private set; }

    public Guid? EstornoOperationId { get; private set; }

    public string? Note { get; private set; }

    public static FinancialPayment Create(
        Guid entryId,
        Guid operationId,
        decimal amount,
        PaymentMethod method,
        DateTime paidAtUtc,
        Guid createdByUserId,
        string? note)
    {
        return new FinancialPayment(
            entryId,
            operationId,
            amount,
            method,
            paidAtUtc,
            createdByUserId,
            note);
    }

    public void Estornar(
        Guid estornadoByUserId,
        string reason,
        Guid estornoOperationId)
    {
        if (Status == FinancialPaymentStatus.Estornado)
        {
            throw new InvalidOperationException("O pagamento ja esta estornado.");
        }

        if (estornadoByUserId == Guid.Empty || estornoOperationId == Guid.Empty)
        {
            throw new ArgumentException("Usuario e operacao sao obrigatorios.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = FinancialPaymentStatus.Estornado;
        EstornadoAtUtc = DateTime.UtcNow;
        EstornadoByUserId = estornadoByUserId;
        EstornoReason = reason.Trim();
        EstornoOperationId = estornoOperationId;
    }
}
