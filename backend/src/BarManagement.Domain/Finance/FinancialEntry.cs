namespace BarManagement.Domain.Finance;

public sealed class FinancialEntry
{
    private static readonly TimeZoneInfo SaoPauloTimeZone = ResolveSaoPauloTimeZone();

    private FinancialEntry()
    {
        Description = string.Empty;
        Supplier = null;
    }

    private FinancialEntry(
        FinancialEntryKind kind,
        Guid categoryId,
        string description,
        decimal amount,
        DateTime competenceDateUtc,
        DateTime dueDateUtc,
        Guid createdByUserId,
        string? supplier,
        Guid? saleId)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Tipo financeiro invalido.");
        }

        if (categoryId == Guid.Empty || createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("Categoria e usuario autenticado sao obrigatorios.");
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor deve ser maior que zero.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Id = Guid.NewGuid();
        Kind = kind;
        CategoryId = categoryId;
        Description = description.Trim();
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        CompetenceDateUtc = NormalizeUtc(competenceDateUtc);
        DueDateUtc = NormalizeUtc(dueDateUtc);
        Status = FinancialEntryStatus.Pendente;
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
        Supplier = string.IsNullOrWhiteSpace(supplier) ? null : supplier.Trim();
        SaleId = saleId;
    }

    public Guid Id { get; private set; }

    public FinancialEntryKind Kind { get; private set; }

    public Guid CategoryId { get; private set; }

    public FinancialCategory Category { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public DateTime CompetenceDateUtc { get; private set; }

    public DateTime DueDateUtc { get; private set; }

    public FinancialEntryStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public Guid? CancelledByUserId { get; private set; }

    public string? CancellationReason { get; private set; }

    public Guid? SaleId { get; private set; }

    public ICollection<FinancialPayment> Payments { get; private set; } =
        new List<FinancialPayment>();

    public ICollection<FinancialEntryAdjustment> Adjustments { get; private set; } =
        new List<FinancialEntryAdjustment>();

    public decimal AdjustedAmount =>
        decimal.Round(
            Amount + Adjustments.Sum(adjustment => adjustment.AmountDelta),
            2,
            MidpointRounding.AwayFromZero);

    public decimal PaidAmount =>
        decimal.Round(
            Payments
                .Where(payment => payment.Status == FinancialPaymentStatus.Confirmado)
                .Sum(payment => payment.Amount),
            2,
            MidpointRounding.AwayFromZero);

    public string? Supplier { get; private set; }

    public static FinancialEntry CreatePayable(
        Guid categoryId,
        string description,
        decimal amount,
        DateTime competenceDateUtc,
        DateTime dueDateUtc,
        Guid createdByUserId,
        string? supplier)
    {
        return new FinancialEntry(
            FinancialEntryKind.Pagar,
            categoryId,
            description,
            amount,
            competenceDateUtc,
            dueDateUtc,
            createdByUserId,
            supplier,
            saleId: null);
    }

    public static FinancialEntry CreateReceivableForSale(
        Guid categoryId,
        Guid saleId,
        string description,
        decimal amount,
        DateTime validatedAtUtc,
        Guid createdByUserId)
    {
        return new FinancialEntry(
            FinancialEntryKind.Receber,
            categoryId,
            description,
            amount,
            validatedAtUtc,
            validatedAtUtc,
            createdByUserId,
            supplier: null,
            saleId);
    }

    public void RecalculateStatus(DateTime nowUtc)
    {
        if (Status == FinancialEntryStatus.Cancelado)
        {
            return;
        }

        var adjustedAmount = AdjustedAmount;
        if (adjustedAmount <= 0)
        {
            Status = FinancialEntryStatus.Cancelado;
            return;
        }

        var paidAmount = PaidAmount;
        if (paidAmount >= adjustedAmount)
        {
            Status = FinancialEntryStatus.Pago;
        }
        else if (paidAmount > 0)
        {
            Status = FinancialEntryStatus.Parcial;
        }
        else if (ToSaoPauloDate(DueDateUtc) < ToSaoPauloDate(nowUtc))
        {
            Status = FinancialEntryStatus.Vencido;
        }
        else
        {
            Status = FinancialEntryStatus.Pendente;
        }
    }

    public static DateOnly ToSaoPauloDate(DateTime instantUtc)
    {
        var utc = NormalizeUtc(instantUtc);
        return DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(utc, SaoPauloTimeZone));
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    private static TimeZoneInfo ResolveSaoPauloTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time");
        }
    }

    public void Cancel(Guid cancelledByUserId, string reason)
    {
        if (Status == FinancialEntryStatus.Cancelado)
        {
            throw new InvalidOperationException("O lancamento ja esta cancelado.");
        }

        if (cancelledByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuario autenticado e obrigatorio.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = FinancialEntryStatus.Cancelado;
        CancelledAtUtc = DateTime.UtcNow;
        CancelledByUserId = cancelledByUserId;
        CancellationReason = reason.Trim();
        UpdatedAtUtc = DateTime.UtcNow;
        UpdatedByUserId = cancelledByUserId;
    }

    public void AddAdjustment(
        decimal amountDelta,
        string reason,
        Guid createdByUserId,
        Guid operationId)
    {
        if (Status == FinancialEntryStatus.Cancelado)
        {
            throw new InvalidOperationException("Nao e possivel ajustar um lancamento cancelado.");
        }

        if (amountDelta == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountDelta), "O ajuste nao pode ser zero.");
        }

        if (operationId == Guid.Empty || createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("Operacao e usuario autenticado sao obrigatorios.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var adjustedAmount = AdjustedAmount + amountDelta;
        if (adjustedAmount <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amountDelta),
                "O valor ajustado deve permanecer maior que zero.");
        }
        if (adjustedAmount < PaidAmount)
        {
            throw new InvalidOperationException(
                "O valor ajustado nao pode ser menor que o total ja recebido ou pago.");
        }

        Adjustments.Add(FinancialEntryAdjustment.Create(
            Id,
            operationId,
            amountDelta,
            reason,
            createdByUserId));
        UpdatedAtUtc = DateTime.UtcNow;
        UpdatedByUserId = createdByUserId;
    }
}
