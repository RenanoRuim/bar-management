using BarManagement.Domain.Finance;

namespace BarManagement.Application.Reports;

public sealed record FinanceDashboardRequest(
    DateTime StartUtc,
    DateTime EndUtc);

public sealed record FinanceAmountGroup(
    string Label,
    decimal Amount);

public sealed record FinanceDashboardResponse(
    string Currency,
    DateTime StartUtc,
    DateTime EndUtc,
    DateTime PreviousStartUtc,
    DateTime PreviousEndUtc,
    decimal ValidatedSales,
    decimal PendingSales,
    int PendingSalesCount,
    decimal ReturnedSales,
    int ReturnedSalesCount,
    decimal CompetenceReceipts,
    decimal CompetencePayments,
    decimal CashInflows,
    decimal CashOutflows,
    decimal OverdueReceivables,
    decimal OverduePayables,
    decimal ReceivablesOutstanding,
    decimal PayablesOutstanding,
    IReadOnlyList<FinanceAmountGroup> ReceivablesByCategory,
    IReadOnlyList<FinanceAmountGroup> PayablesByCategory,
    IReadOnlyList<FinanceAmountGroup> CashInflowsByMethod,
    IReadOnlyList<FinanceAmountGroup> CashOutflowsByMethod,
    FinanceDashboardComparison Comparison);

public sealed record FinanceDashboardComparison(
    decimal ValidatedSales,
    decimal CompetenceReceipts,
    decimal CompetencePayments,
    decimal CashInflows,
    decimal CashOutflows);
