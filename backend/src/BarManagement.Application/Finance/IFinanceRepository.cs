using BarManagement.Domain.Finance;

namespace BarManagement.Application.Finance;

public interface IFinanceRepository
{
    Task<IReadOnlyList<FinancialCategory>> GetCategoriesAsync(
        FinancialCategoryKind? kind,
        CancellationToken cancellationToken);

    Task<FinancialCategory?> GetCategoryAsync(Guid id, CancellationToken cancellationToken);

    Task<FinancialCategory> CreateCategoryAsync(
        string name,
        FinancialCategoryKind kind,
        CancellationToken cancellationToken);

    Task<FinancialCategory?> UpdateCategoryAsync(
        Guid id,
        string name,
        CancellationToken cancellationToken);

    Task<FinanceOperationStatus> DeactivateCategoryAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<FinancialEntry>> GetEntriesAsync(
        FinancialEntryKind? kind,
        FinancialEntryStatus? status,
        CancellationToken cancellationToken);

    Task<FinancialEntry?> GetEntryAsync(Guid id, CancellationToken cancellationToken);

    Task<FinanceOperationResult> CreatePayableAsync(
        Guid categoryId,
        string description,
        decimal amount,
        DateTime competenceDateUtc,
        DateTime dueDateUtc,
        Guid createdByUserId,
        string? supplier,
        CancellationToken cancellationToken);

    Task<FinanceOperationResult> AdjustEntryAsync(
        Guid entryId,
        Guid operationId,
        decimal amountDelta,
        string reason,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<FinanceOperationResult> CancelEntryAsync(
        Guid entryId,
        string reason,
        Guid cancelledByUserId,
        CancellationToken cancellationToken);

    Task<FinanceOperationResult> RegisterPaymentAsync(
        Guid entryId,
        Guid operationId,
        decimal amount,
        PaymentMethod method,
        DateTime paidAtUtc,
        Guid createdByUserId,
        string? note,
        CancellationToken cancellationToken);

    Task<FinanceOperationResult> EstornarPaymentAsync(
        Guid paymentId,
        Guid operationId,
        string reason,
        Guid estornadoByUserId,
        CancellationToken cancellationToken);
}
