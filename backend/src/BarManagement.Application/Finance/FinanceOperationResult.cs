using BarManagement.Domain.Finance;

namespace BarManagement.Application.Finance;

public sealed record FinanceOperationResult(
    FinanceOperationStatus Status,
    FinancialEntry? Entry = null,
    FinancialPayment? Payment = null);
