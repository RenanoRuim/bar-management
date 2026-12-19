using BarManagement.Domain.Finance;

namespace BarManagement.Application.Finance;

public sealed class FinanceService : IFinanceService
{
    private readonly IFinanceRepository _repository;

    public FinanceService(IFinanceRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<FinancialCategory>> GetCategoriesAsync(
        FinancialCategoryKind? kind,
        CancellationToken cancellationToken)
    {
        return _repository.GetCategoriesAsync(kind, cancellationToken);
    }

    public Task<FinancialCategory?> GetCategoryAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return _repository.GetCategoryAsync(id, cancellationToken);
    }

    public Task<FinancialCategory> CreateCategoryAsync(
        string name,
        FinancialCategoryKind kind,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        return _repository.CreateCategoryAsync(name, kind, cancellationToken);
    }

    public Task<FinancialCategory?> UpdateCategoryAsync(
        Guid id,
        string name,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _repository.UpdateCategoryAsync(id, name, cancellationToken);
    }

    public Task<FinanceOperationStatus> DeactivateCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        return _repository.DeactivateCategoryAsync(id, cancellationToken);
    }

    public Task<IReadOnlyList<FinancialEntry>> GetEntriesAsync(
        FinancialEntryKind? kind,
        FinancialEntryStatus? status,
        CancellationToken cancellationToken)
    {
        return _repository.GetEntriesAsync(kind, status, cancellationToken);
    }

    public Task<FinancialEntry?> GetEntryAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return _repository.GetEntryAsync(id, cancellationToken);
    }

    public Task<FinanceOperationResult> CreatePayableAsync(
        Guid categoryId,
        string description,
        decimal amount,
        DateTime competenceDateUtc,
        DateTime dueDateUtc,
        Guid createdByUserId,
        string? supplier,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        return _repository.CreatePayableAsync(
            categoryId,
            description,
            amount,
            competenceDateUtc,
            dueDateUtc,
            createdByUserId,
            supplier,
            cancellationToken);
    }

    public Task<FinanceOperationResult> AdjustEntryAsync(
        Guid entryId,
        Guid operationId,
        decimal amountDelta,
        string reason,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.AdjustEntryAsync(
            entryId,
            operationId,
            amountDelta,
            reason,
            createdByUserId,
            cancellationToken);
    }

    public Task<FinanceOperationResult> CancelEntryAsync(
        Guid entryId,
        string reason,
        Guid cancelledByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.CancelEntryAsync(
            entryId,
            reason,
            cancelledByUserId,
            cancellationToken);
    }

    public Task<FinanceOperationResult> RegisterPaymentAsync(
        Guid entryId,
        Guid operationId,
        decimal amount,
        PaymentMethod method,
        DateTime paidAtUtc,
        Guid createdByUserId,
        string? note,
        CancellationToken cancellationToken)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method));
        }

        return _repository.RegisterPaymentAsync(
            entryId,
            operationId,
            amount,
            method,
            paidAtUtc,
            createdByUserId,
            note,
            cancellationToken);
    }

    public Task<FinanceOperationResult> EstornarPaymentAsync(
        Guid paymentId,
        Guid operationId,
        string reason,
        Guid estornadoByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.EstornarPaymentAsync(
            paymentId,
            operationId,
            reason,
            estornadoByUserId,
            cancellationToken);
    }
}
